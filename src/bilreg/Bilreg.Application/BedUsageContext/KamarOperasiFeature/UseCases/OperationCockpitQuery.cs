using System.Diagnostics;
using System.Text.Json;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public sealed class KmoCockpitCompositionOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);
    public int MaxConcurrency { get; init; } = 4;
}

public sealed record GetKmoCockpitListQuery(
    KmoCockpitListRequest Request,
    string? CorrelationId = null) : IRequest<KmoCockpitListResponse>;

public sealed record GetKmoCockpitDetailQuery(
    string OrderOpId,
    string? CorrelationId = null) : IRequest<KmoCockpitDetailResponse>;

public sealed class GetKmoCockpitListHandler : IRequestHandler<GetKmoCockpitListQuery, KmoCockpitListResponse>
{
    private readonly IKmoOperationSourceReader _sourceReader;
    private readonly IPreOpClearanceRepo _preOpClearanceRepo;
    private readonly IScheduleOpRepo _scheduleOpRepo;
    private readonly IMergeBillingRepo _mergeBillingRepo;
    private readonly IKmoConfigResolver _configResolver;
    private readonly ILogger<GetKmoCockpitListHandler> _logger;
    private readonly KmoCockpitCompositionOptions _options;
    private readonly TimeProvider _timeProvider;

    public GetKmoCockpitListHandler(
        IKmoOperationSourceReader sourceReader,
        IPreOpClearanceRepo preOpClearanceRepo,
        IScheduleOpRepo scheduleOpRepo,
        IMergeBillingRepo mergeBillingRepo,
        IKmoConfigResolver configResolver,
        ILogger<GetKmoCockpitListHandler>? logger = null,
        KmoCockpitCompositionOptions? options = null,
        TimeProvider? timeProvider = null)
    {
        _sourceReader = sourceReader;
        _preOpClearanceRepo = preOpClearanceRepo;
        _scheduleOpRepo = scheduleOpRepo;
        _mergeBillingRepo = mergeBillingRepo;
        _configResolver = configResolver;
        _logger = logger ?? NullLogger<GetKmoCockpitListHandler>.Instance;
        _options = options ?? new KmoCockpitCompositionOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<KmoCockpitListResponse> Handle(GetKmoCockpitListQuery query, CancellationToken cancellationToken)
    {
        var req = query.Request ?? throw new KmoBusinessException("KMO_INVALID_REQUEST", "Request cockpit list wajib diisi.", 400);
        var correlationId = KmoCockpitComposer.ResolveCorrelationId(query.CorrelationId);

        using var scope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = correlationId,
            ["BusinessDate"] = req.BusinessDate.ToString("yyyy-MM-dd"),
            ["Operation"] = "CockpitList"
        });

        using var composer = new KmoCockpitComposer(_options, correlationId, "CockpitList", _logger, cancellationToken);

        var sourceCasesTask = composer.RunAsync("KMO",
            _ => _sourceReader.ListCockpitSourceCases(req.BusinessDate, req.IncludeOvernight, req.IncludePendingMaterial));
        var slaHoursTask = composer.RunAsync("KMO",
            _ => _configResolver.ResolvePendingMaterialSlaHours());

        await Task.WhenAll(sourceCasesTask, slaHoursTask);

        var sourceCases = await sourceCasesTask;
        var slaHours = await slaHoursTask;
        var now = _timeProvider.GetLocalNow().DateTime;

        // Pre-filter by operational status, today/overnight/pending-material, and CITO before enriching
        var candidateCases = new List<(KmoCockpitCaseSource Source, KmoOperationState State, KmoMaterialStatus MaterialStatus, bool Cito, bool IsOvernight, DateTime EffectiveDate)>();
        foreach (var src in sourceCases)
        {
            var state = (KmoOperationState)src.OrderOpState;
            if (state == KmoOperationState.Cancelled && req.Status != KmoOperationState.Cancelled)
                continue;

            var materialStatus = KmoCockpitComposer.ResolveMaterialStatus(src.MaterialStatus, src.StatusMaterialUsage);
            var cito = src.UrgencyLevel == (int)UrgencyLevelEnum.Cito;
            var effectiveDate = KmoCockpitComposer.ResolveEffectiveDate(src);
            var effectiveDay = DateOnly.FromDateTime(effectiveDate);
            var isToday = effectiveDay == req.BusinessDate
                          || DateOnly.FromDateTime(src.OrderDate) == req.BusinessDate
                          || (src.ScheduledDate.Year < 3000 && DateOnly.FromDateTime(src.ScheduledDate) == req.BusinessDate);
            var isOvernight = effectiveDay < req.BusinessDate
                              && (state == KmoOperationState.OpStarted || state == KmoOperationState.RecoveryStarted);
            var isPendingMaterial = materialStatus == KmoMaterialStatus.PendingMaterialFinalization;

            if (!isToday && !(req.IncludeOvernight && isOvernight) && !(req.IncludePendingMaterial && isPendingMaterial))
                continue;

            if (req.Status.HasValue && state != req.Status.Value)
                continue;

            if (req.Cito.HasValue && cito != req.Cito.Value)
                continue;

            candidateCases.Add((src, state, materialStatus, cito, isOvernight, effectiveDate));
        }

        // Bounded parallel enrichment from KMO-PREOP, KMO-JADWAL, and TRK/ADM (merge references)
        var distinctRegIds = candidateCases
            .Select(x => x.Source.RegId)
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var mergeTasks = distinctRegIds.ToDictionary(
            regId => regId,
            regId => composer.RunAsync("TRK", _ => (
                TargetRegId: _mergeBillingRepo.GetTargetRegId(regId),
                SourceRegIds: (IReadOnlyList<string>)(_mergeBillingRepo.GetMergedSourceRegIds(regId)?.ToList() ?? [])
            )),
            StringComparer.OrdinalIgnoreCase);

        var preOpTasks = candidateCases.ToDictionary(
            x => x.Source.OrderOpId,
            x => composer.RunAsync("KMO-PREOP", _ => _preOpClearanceRepo.GetLatestByOrderOpId(x.Source.OrderOpId).GetValueOrDefault()),
            StringComparer.OrdinalIgnoreCase);

        var scheduleTasks = candidateCases
            .Where(x => !string.IsNullOrWhiteSpace(x.Source.ScheduleOpId) && x.Source.ScheduleOpId != "-")
            .ToDictionary(
                x => x.Source.OrderOpId,
                x => composer.RunAsync("KMO-JADWAL", _ => _scheduleOpRepo.LoadEntity(ScheduleOpModel.Key(x.Source.ScheduleOpId)).GetValueOrDefault()),
                StringComparer.OrdinalIgnoreCase);

        await Task.WhenAll(
            mergeTasks.Values
                .Cast<Task>()
                .Concat(preOpTasks.Values)
                .Concat(scheduleTasks.Values));

        var items = new List<KmoCockpitListItem>(candidateCases.Count);
        foreach (var (src, state, materialStatus, cito, isOvernight, effectiveDate) in candidateCases)
        {
            var preOp = preOpTasks[src.OrderOpId].Result;
            var schedule = scheduleTasks.TryGetValue(src.OrderOpId, out var schedTask) ? schedTask.Result : null;
            var mergeInfo = !string.IsNullOrWhiteSpace(src.RegId) && mergeTasks.TryGetValue(src.RegId, out var mTask)
                ? mTask.Result
                : (TargetRegId: (string?)null, SourceRegIds: (IReadOnlyList<string>)[]);

            var whoComplete = KmoCockpitComposer.IsWhoChecklistComplete(src.WhoChecklistJson);
            var preOpCleared = state >= KmoOperationState.PreOpCleared
                               || preOp?.ClearanceStatus == PreOpClearanceStatusEnum.Cleared
                               || preOp?.ClearanceStatus == PreOpClearanceStatusEnum.EmergencyOverridden;
            var emrPending = string.Equals(src.StatusEmr, "EARLY_EXIT_PENDING_EMR", StringComparison.OrdinalIgnoreCase)
                             || string.Equals(src.StatusEmr, "PENDING_SIGN_OFF", StringComparison.OrdinalIgnoreCase)
                             || preOp?.StatusSignOffOverrideEmr == PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff;
            var materialFinalized = materialStatus is KmoMaterialStatus.Finalized or KmoMaterialStatus.Amended or KmoMaterialStatus.NoMaterial;

            var readiness = new KmoReadiness(
                PreOpCleared: preOpCleared,
                WhoChecklistComplete: whoComplete,
                MaterialFinalized: materialFinalized,
                EmrSignOffPending: emrPending);

            DateTime? scheduledAt = schedule is not null && schedule.StartOpDate.Year < 3000
                ? schedule.StartOpDate
                : (src.ScheduledDate.Year < 3000 ? src.ScheduledDate : (src.PreferedDate.Year < 3000 ? src.PreferedDate : null));

            var kamarName = schedule?.KamarOp?.KamarName;
            if (string.IsNullOrWhiteSpace(kamarName) || kamarName == "-")
                kamarName = null;

            var dokterOperatorName = !string.IsNullOrWhiteSpace(src.DokterOperatorName)
                ? src.DokterOperatorName
                : (!string.IsNullOrWhiteSpace(schedule?.TeamLead?.PpaName) ? schedule.TeamLead.PpaName : src.DokterPengorderName);

            DateTime? pendingDueAt = null;
            double? slaElapsedHours = null;
            var slaBreached = false;

            if (materialStatus == KmoMaterialStatus.PendingMaterialFinalization)
            {
                var anchor = KmoCockpitComposer.ResolveSlaAnchor(src, effectiveDate);
                var due = src.PendingDueAt.Year < 3000 ? src.PendingDueAt : anchor.AddHours(slaHours);
                var slaStart = due.AddHours(-slaHours);
                pendingDueAt = due;
                slaElapsedHours = Math.Round(Math.Max(0, (now - slaStart).TotalHours), 2);
                slaBreached = now > due;
            }

            var item = new KmoCockpitListItem(
                OrderOpId: src.OrderOpId,
                RegId: src.RegId,
                PasienId: src.PasienId,
                PatientName: src.PatientName,
                State: state,
                Cito: cito,
                MaterialStatus: materialStatus,
                Readiness: readiness,
                ScheduledAt: scheduledAt,
                PendingMaterialDueAt: pendingDueAt,
                SlaBreached: slaBreached,
                SlaElapsedHours: slaElapsedHours,
                NamaOperasi: src.NamaOperasi,
                KamarName: kamarName,
                DokterOperatorName: dokterOperatorName,
                IsOvernight: isOvernight,
                MergedTargetRegId: mergeInfo.TargetRegId,
                MergedSourceRegIds: mergeInfo.SourceRegIds);

            if (!KmoCockpitComposer.MatchesKeyword(item, src.DokterPengorderName, req.Keyword))
                continue;

            items.Add(item);
        }

        var ordered = items
            .OrderByDescending(x => x.SlaBreached)
            .ThenByDescending(x => x.Cito)
            .ThenBy(x => x.ScheduledAt ?? DateTime.MaxValue)
            .ThenBy(x => x.OrderOpId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new KmoCockpitListResponse(ordered, ordered.Count, req.BusinessDate, correlationId);
    }
}

public sealed class GetKmoCockpitDetailHandler : IRequestHandler<GetKmoCockpitDetailQuery, KmoCockpitDetailResponse>
{
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpResourceRepo _orderOpResourceRepo;
    private readonly IPreOpClearanceRepo _preOpClearanceRepo;
    private readonly IScheduleOpRepo _scheduleOpRepo;
    private readonly IDischargeOpRepo _dischargeOpRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoOperationSourceReader _sourceReader;
    private readonly IKmoConfigResolver _configResolver;
    private readonly IRegRepo _regRepo;
    private readonly IKamarRepo _kamarRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly ITarifRepo _tarifRepo;
    private readonly INilaiTarifRepo _nilaiTarifRepo;
    private readonly ITarifBarangRepo _tarifBarangRepo;
    private readonly ITindakanRepo _tindakanRepo;
    private readonly ITataRekeningRepo _tataRekeningRepo;
    private readonly IMergeBillingRepo _mergeBillingRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly ILogger<GetKmoCockpitDetailHandler> _logger;
    private readonly KmoCockpitCompositionOptions _options;
    private readonly TimeProvider _timeProvider;

    public GetKmoCockpitDetailHandler(
        IOrderOpRepo orderOpRepo,
        IOpCaseRepo opCaseRepo,
        IOrderOpResourceRepo orderOpResourceRepo,
        IPreOpClearanceRepo preOpClearanceRepo,
        IScheduleOpRepo scheduleOpRepo,
        IDischargeOpRepo dischargeOpRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoOperationSourceReader sourceReader,
        IKmoConfigResolver configResolver,
        IRegRepo regRepo,
        IKamarRepo kamarRepo,
        ILayananRepo layananRepo,
        ITarifRepo tarifRepo,
        INilaiTarifRepo nilaiTarifRepo,
        ITarifBarangRepo tarifBarangRepo,
        ITindakanRepo tindakanRepo,
        ITataRekeningRepo tataRekeningRepo,
        IMergeBillingRepo mergeBillingRepo,
        IBrgRepo brgRepo,
        ILogger<GetKmoCockpitDetailHandler>? logger = null,
        KmoCockpitCompositionOptions? options = null,
        TimeProvider? timeProvider = null)
    {
        _orderOpRepo = orderOpRepo;
        _opCaseRepo = opCaseRepo;
        _orderOpResourceRepo = orderOpResourceRepo;
        _preOpClearanceRepo = preOpClearanceRepo;
        _scheduleOpRepo = scheduleOpRepo;
        _dischargeOpRepo = dischargeOpRepo;
        _auditRepo = auditRepo;
        _sourceReader = sourceReader;
        _configResolver = configResolver;
        _regRepo = regRepo;
        _kamarRepo = kamarRepo;
        _layananRepo = layananRepo;
        _tarifRepo = tarifRepo;
        _nilaiTarifRepo = nilaiTarifRepo;
        _tarifBarangRepo = tarifBarangRepo;
        _tindakanRepo = tindakanRepo;
        _tataRekeningRepo = tataRekeningRepo;
        _mergeBillingRepo = mergeBillingRepo;
        _brgRepo = brgRepo;
        _logger = logger ?? NullLogger<GetKmoCockpitDetailHandler>.Instance;
        _options = options ?? new KmoCockpitCompositionOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<KmoCockpitDetailResponse> Handle(GetKmoCockpitDetailQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.OrderOpId))
            throw new KmoBusinessException("KMO_INVALID_REQUEST", "OrderOpId wajib diisi.", 400);

        var correlationId = KmoCockpitComposer.ResolveCorrelationId(query.CorrelationId);
        using var scope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = correlationId,
            ["OrderOpId"] = query.OrderOpId,
            ["Operation"] = "Detail"
        });

        using var composer = new KmoCockpitComposer(_options, correlationId, "Detail", _logger, cancellationToken);

        var orderOpTask = composer.RunAsync("KMO", _ => _orderOpRepo.LoadEntity(OrderOpModel.Key(query.OrderOpId)).GetValueOrDefault());
        var opCaseTask = composer.RunAsync("KMO", _ => _opCaseRepo.LoadEntity(OrderOpModel.Key(query.OrderOpId)).GetValueOrDefault());
        await Task.WhenAll(orderOpTask, opCaseTask);

        var orderOp = await orderOpTask;
        var opCase = await opCaseTask;
        if (orderOp is null || opCase is null)
        {
            throw new KmoBusinessException(
                "KMO_ORDER_NOT_FOUND",
                $"Operasi dengan OrderOpId {query.OrderOpId} tidak ditemukan.",
                404,
                new { orderOpId = query.OrderOpId, correlationId });
        }

        var regKey = RegModel.Key(opCase.Reg.RegId);
        var hasScheduleId = !string.IsNullOrWhiteSpace(opCase.ScheduleOp?.ScheduleOpId) && opCase.ScheduleOp.ScheduleOpId != "-";
        var hasDischargeId = !string.IsNullOrWhiteSpace(opCase.DischargeOp?.DischargeOpId) && opCase.DischargeOp.DischargeOpId != "-";
        var hasTarifId = !string.IsNullOrWhiteSpace(orderOp.TarifOperasi?.TarifId) && orderOp.TarifOperasi.TarifId != "-";
        var hasRegId = !string.IsNullOrWhiteSpace(opCase.Reg?.RegId) && opCase.Reg.RegId != "-";

        var resourcesTask = composer.RunAsync("KMO", _ => _orderOpResourceRepo.ListData(query.OrderOpId)?.ToList() ?? []);
        var materialTask = composer.RunAsync("KMO", _ => _sourceReader.GetMaterialStaging(query.OrderOpId));
        var latestVersionTask = composer.RunAsync("KMO", _ => _auditRepo.GetLatestVersion(query.OrderOpId));
        var floorStockIdTask = composer.RunAsync("KMO", _ => _configResolver.ResolveFloorStockLayananId());
        var depoFarmasiIdTask = composer.RunAsync("KMO", _ => _configResolver.ResolveDepoFarmasiLayananId());
        var slaHoursTask = composer.RunAsync("KMO", _ => _configResolver.ResolvePendingMaterialSlaHours());
        var dischargeTask = hasDischargeId
            ? composer.RunAsync("KMO", _ => _dischargeOpRepo.LoadEntity(DischargeOpModel.Key(opCase.DischargeOp!.DischargeOpId)).GetValueOrDefault())
            : Task.FromResult<DischargeOpModel?>(null);

        var preOpTask = composer.RunAsync("KMO-PREOP", _ => _preOpClearanceRepo.GetLatestByOrderOpId(query.OrderOpId).GetValueOrDefault());
        var scheduleTask = hasScheduleId
            ? composer.RunAsync("KMO-JADWAL", _ => _scheduleOpRepo.LoadEntity(ScheduleOpModel.Key(opCase.ScheduleOp!.ScheduleOpId)).GetValueOrDefault())
            : composer.RunAsync("KMO-JADWAL", _ =>
            {
                var list = _scheduleOpRepo.ListData(PasienModel.Key(orderOp.Pasien.PasienId))?.ToList() ?? [];
                var match = list.Where(x => !x.IsVoid).FirstOrDefault(x => x.OrderOp.OrderOpId == orderOp.OrderOpId);
                return match is null ? null : _scheduleOpRepo.LoadEntity(ScheduleOpModel.Key(match.ScheduleOpId)).GetValueOrDefault();
            });

        var regTask = hasRegId
            ? composer.RunAsync("ADM", _ => _regRepo.LoadEntity(regKey).GetValueOrDefault())
            : Task.FromResult<RegModel?>(null);

        var tarifTask = hasTarifId
            ? composer.RunAsync("TRK", _ => _tarifRepo.LoadEntity(TarifType.Key(orderOp.TarifOperasi!.TarifId)).GetValueOrDefault())
            : Task.FromResult<TarifType?>(null);
        var nilaiTarifTask = hasTarifId
            ? composer.RunAsync("TRK", _ => _nilaiTarifRepo.LoadFirstActiveRate(TarifType.Key(orderOp.TarifOperasi!.TarifId)).GetValueOrDefault())
            : Task.FromResult<NilaiTarifType?>(null);
        var tarifBarangTask = hasTarifId
            ? composer.RunAsync("TRK", _ => _tarifBarangRepo.ListData(TarifType.Key(orderOp.TarifOperasi!.TarifId))?.ToList() ?? [])
            : Task.FromResult(new List<TarifBarangType>());
        var tindakanTask = hasRegId
            ? composer.RunAsync("TRK", _ => _tindakanRepo.ListData(regKey)?.ToList() ?? [])
            : Task.FromResult(new List<Bilreg.Domain.ChargeContext.TindakanFeature.TindakanView>());
        var tataRekeningTask = hasRegId
            ? composer.RunAsync("TRK", _ => _tataRekeningRepo.LoadEntity(regKey).GetValueOrDefault())
            : Task.FromResult<Bilreg.Domain.PaymentContext.TataRekeningFeature.TataRekeningModel?>(null);
        var mergedTargetTask = hasRegId
            ? composer.RunAsync("TRK", _ => _mergeBillingRepo.GetTargetRegId(opCase.Reg.RegId))
            : Task.FromResult<string?>(null);
        var mergedSourcesTask = hasRegId
            ? composer.RunAsync("TRK", _ => _mergeBillingRepo.GetMergedSourceRegIds(opCase.Reg.RegId)?.ToList() ?? [])
            : Task.FromResult(new List<string>());

        await Task.WhenAll(
            resourcesTask, materialTask, latestVersionTask, floorStockIdTask, depoFarmasiIdTask,
            slaHoursTask, dischargeTask, preOpTask, scheduleTask, regTask,
            tarifTask, nilaiTarifTask, tarifBarangTask, tindakanTask, tataRekeningTask,
            mergedTargetTask, mergedSourcesTask);

        var resources = await resourcesTask;
        var material = await materialTask;
        var latestVersion = await latestVersionTask;
        var floorStockId = await floorStockIdTask;
        var depoFarmasiId = await depoFarmasiIdTask;
        var slaHours = await slaHoursTask;
        var discharge = await dischargeTask;
        var preOp = await preOpTask;
        var schedule = await scheduleTask;
        var reg = await regTask;
        var tarif = await tarifTask;
        var nilaiTarif = await nilaiTarifTask;
        var tarifBarangs = await tarifBarangTask;
        var tindakanList = await tindakanTask;
        var tataRekening = await tataRekeningTask;
        var mergedTargetRegId = await mergedTargetTask;
        var mergedSourceRegIds = await mergedSourcesTask;

        // Secondary ORG & INV lookups based on resolved IDs
        var kamarId = schedule?.KamarOp?.KamarId;
        var hasKamarId = !string.IsNullOrWhiteSpace(kamarId) && kamarId != "-";
        var kamarTask = hasKamarId
            ? composer.RunAsync("ORG", _ => _kamarRepo.LoadEntity(KamarType.Key(kamarId!)).GetValueOrDefault())
            : Task.FromResult<KamarType?>(null);

        var layananIds = new[] { orderOp.LayananPengorder?.LayananId, floorStockId, depoFarmasiId }
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var layananTasks = layananIds.ToDictionary(
            id => id!,
            id => composer.RunAsync("ORG", _ => _layananRepo.LoadEntity(LayananType.Key(id!)).GetValueOrDefault()),
            StringComparer.OrdinalIgnoreCase);

        var brgIds = (material?.Lines ?? [])
            .Select(l => l.BrgId)
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var brgTasks = brgIds.ToDictionary(
            id => id,
            id => composer.RunAsync("INV", _ => _brgRepo.LoadEntity(BrgKey(id)).GetValueOrDefault()),
            StringComparer.OrdinalIgnoreCase);

        await Task.WhenAll(
            new Task[] { kamarTask }
                .Concat(layananTasks.Values)
                .Concat(brgTasks.Values));

        var kamar = await kamarTask;
        var state = (KmoOperationState)opCase.OrderOpState;
        var materialStatus = KmoCockpitComposer.ResolveMaterialStatus(material?.Header.MaterialStatus, opCase.StatusMaterialUsage);
        var aggregateVersion = Math.Max(opCase.AggregateVersion, latestVersion);
        var now = _timeProvider.GetLocalNow().DateTime;

        var whoParsed = KmoCockpitComposer.ParseWhoChecklist(opCase.WhoChecklistJson);
        var preOpCleared = state >= KmoOperationState.PreOpCleared
                           || preOp?.ClearanceStatus == PreOpClearanceStatusEnum.Cleared
                           || preOp?.ClearanceStatus == PreOpClearanceStatusEnum.EmergencyOverridden;
        var emrPending = string.Equals(opCase.StatusEmr, "EARLY_EXIT_PENDING_EMR", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(opCase.StatusEmr, "PENDING_SIGN_OFF", StringComparison.OrdinalIgnoreCase)
                         || preOp?.StatusSignOffOverrideEmr == PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff;
        var materialFinalized = materialStatus is KmoMaterialStatus.Finalized or KmoMaterialStatus.Amended or KmoMaterialStatus.NoMaterial;

        var readiness = new KmoReadiness(
            PreOpCleared: preOpCleared,
            WhoChecklistComplete: whoParsed.IsComplete,
            MaterialFinalized: materialFinalized,
            EmrSignOffPending: emrPending);

        DateTime? pendingDueAt = null;
        double? slaElapsedHours = null;
        var slaBreached = false;
        if (materialStatus == KmoMaterialStatus.PendingMaterialFinalization)
        {
            var anchor = opCase.DischargeOp?.DischargedDate is { Year: < 3000 } d ? d
                : (opCase.RoomOutDate.Year < 3000 ? opCase.RoomOutDate : opCase.OrderOp.OrderDate);
            var due = material?.Header.PendingDueAt is { Year: < 3000 } p ? p : anchor.AddHours(slaHours);
            var slaStart = due.AddHours(-slaHours);
            pendingDueAt = due;
            slaElapsedHours = Math.Round(Math.Max(0, (now - slaStart).TotalHours), 2);
            slaBreached = now > due;
        }

        var occupancyMinutes = opCase.RoomInDate.Year < 3000 && opCase.RoomOutDate.Year < 3000
            ? (int?)Math.Max(0, (int)Math.Round((opCase.RoomOutDate - opCase.RoomInDate).TotalMinutes))
            : null;

        var floorStockName = !string.IsNullOrWhiteSpace(floorStockId) && layananTasks.TryGetValue(floorStockId, out var fsTask)
            ? fsTask.Result?.LayananName
            : null;
        var depoFarmasiName = !string.IsNullOrWhiteSpace(depoFarmasiId) && layananTasks.TryGetValue(depoFarmasiId, out var dfTask)
            ? dfTask.Result?.LayananName
            : null;

        var actualTeam = KmoCockpitComposer.ParseActualTeam(opCase.ActualTeamJson);
        var scheduledTeam = schedule?.ListPpa?
            .Select(p => new
            {
                ppaId = p.Ppa.PpaId,
                ppaName = p.Ppa.PpaName,
                profesi = p.Profesi.ProfesiName,
                spesialis = p.GroupSpesialis.GroupSpesialisName
            })
            .ToList();

        var materialLines = (material?.Lines ?? []).Select(line =>
        {
            var brg = !string.IsNullOrWhiteSpace(line.BrgId) && brgTasks.TryGetValue(line.BrgId, out var bt)
                ? bt.Result
                : null;
            return new
            {
                line.MaterialLineId,
                line.MaterialId,
                line.LineType,
                line.BrgId,
                brgName = brg?.BrgName ?? string.Empty,
                satuan = brg?.SatuanKecil?.SatuanName ?? string.Empty,
                line.Quantity,
                line.CostClassification,
                line.SourceServiceId,
                line.PhysicalNoBatch,
                physicalTglEd = line.PhysicalTglEd.Year < 3000 ? (DateTime?)line.PhysicalTglEd : null,
                line.StockBatchId,
                line.TargetStockLayer,
                line.PostingReference,
                line.ReversalReference,
                line.LineVersion,
                line.IsPosted
            };
        }).ToList();

        var workbenchObj = new
        {
            orderOpId = opCase.OrderOpId,
            regId = opCase.Reg.RegId,
            pasienId = opCase.Pasien.PasienId,
            patientName = opCase.Pasien.PasienName,
            namaOperasi = orderOp.NamaOperasi,
            prosedurTambahan = orderOp.ProsedurTambahan,
            urgencyLevel = orderOp.UrgencyLevel.ToString(),
            cito = orderOp.UrgencyLevel == UrgencyLevelEnum.Cito,
            state = state.ToString(),
            materialStatus = materialStatus.ToString(),
            aggregateVersion,
            kamarId = kamar?.KamarId ?? schedule?.KamarOp?.KamarId,
            kamarName = kamar?.KamarName ?? schedule?.KamarOp?.KamarName,
            dokterOperatorId = orderOp.DokterOperator.PpaId,
            dokterOperatorName = orderOp.DokterOperator.PpaName,
            dokterPengorderId = orderOp.DokterPengorder.PpaId,
            dokterPengorderName = orderOp.DokterPengorder.PpaName
        };

        var orderOpReadOnly = new
        {
            orderOp.OrderOpId,
            orderOp.OrderDate,
            orderOp.PreferedDate,
            orderOp.EstimasiDurasiInMinutes,
            orderOp.NamaOperasi,
            orderOp.ProsedurTambahan,
            klasifikasiOperasi = orderOp.KlasifikasiOperasi.ToString(),
            anestesiPlan = orderOp.AnestesiPlan.ToString(),
            postOpCareUnit = orderOp.PostOpCareUnit.ToString(),
            urgencyLevel = orderOp.UrgencyLevel.ToString(),
            orderOp.SpecialEquipment,
            icd10 = new { orderOp.Icd10.Icd10Id, orderOp.Icd10.Icd10Name },
            jenisOperasi = new { orderOp.JenisOperasi.JenisOperasiId, orderOp.JenisOperasi.JenisOperasiName },
            dokterPengorder = new { orderOp.DokterPengorder.PpaId, orderOp.DokterPengorder.PpaName },
            dokterOperator = new { orderOp.DokterOperator.PpaId, orderOp.DokterOperator.PpaName },
            layananPengorder = new { orderOp.LayananPengorder.LayananId, orderOp.LayananPengorder.LayananName },
            tarifOperasi = new { orderOp.TarifOperasi.TarifId, orderOp.TarifOperasi.TarifName },
            orderOp.AlasanBatal
        };

        var scheduleObj = schedule is null
            ? null
            : new
            {
                schedule.ScheduleOpId,
                schedule.ScheduleOpDate,
                schedule.TglOp,
                startOpDate = schedule.StartOpDate.Year < 3000 ? (DateTime?)schedule.StartOpDate : null,
                endOpDate = schedule.EndOpDate.Year < 3000 ? (DateTime?)schedule.EndOpDate : null,
                schedule.Durasi,
                schedule.TurnoverBuffer,
                kamarId = kamar?.KamarId ?? schedule.KamarOp.KamarId,
                kamarName = kamar?.KamarName ?? schedule.KamarOp.KamarName,
                teamLeadId = schedule.TeamLead.PpaId,
                teamLeadName = schedule.TeamLead.PpaName,
                schedule.IsDraft
            };

        var milestonesObj = new
        {
            orderDate = orderOp.OrderDate,
            scheduledDate = opCase.ScheduleOp.ScheduledDate.Year < 3000 ? (DateTime?)opCase.ScheduleOp.ScheduledDate : null,
            startedDate = opCase.DuranteOp.StartTime.Year < 3000 ? (DateTime?)opCase.DuranteOp.StartTime : null,
            roomInDate = opCase.RoomInDate.Year < 3000 ? (DateTime?)opCase.RoomInDate : null,
            roomOutDate = opCase.RoomOutDate.Year < 3000 ? (DateTime?)opCase.RoomOutDate : null,
            finishedDate = opCase.DuranteOp.FinishTime.Year < 3000 ? (DateTime?)opCase.DuranteOp.FinishTime : null,
            dischargedDate = opCase.DischargeOp.DischargedDate.Year < 3000 ? (DateTime?)opCase.DischargeOp.DischargedDate : null,
            occupancyMinutes
        };

        var teamObj = new
        {
            actualTeam,
            scheduledTeam,
            dokterOperator = new { orderOp.DokterOperator.PpaId, orderOp.DokterOperator.PpaName },
            dokterPengorder = new { orderOp.DokterPengorder.PpaId, orderOp.DokterPengorder.PpaName }
        };

        var whoObj = new
        {
            whoParsed.TimeOutComplete,
            whoParsed.SignOutComplete,
            whoParsed.GauzeAndInstrumentCountMatch,
            whoParsed.SpecimenReference,
            whoParsed.IsComplete,
            rawJson = opCase.WhoChecklistJson
        };

        var tariffObj = new
        {
            plannedTarifId = orderOp.TarifOperasi?.TarifId,
            plannedTarifName = tarif?.TarifName ?? orderOp.TarifOperasi?.TarifName,
            activeNilaiTarifId = nilaiTarif?.NilaiTarifId,
            activePrice = nilaiTarif?.Nilai,
            bomItems = tarifBarangs.Select(b => new { b.BrgId, b.BrgName, b.SatuanName, b.QtyBarang }).ToList(),
            postedTindakanCount = tindakanList.Count,
            postedTindakanIds = tindakanList.Select(t => t.TindakanId).ToList()
        };

        var materialObj = new
        {
            materialId = material?.Header.MaterialId,
            materialStatus = materialStatus.ToString(),
            materialVersion = material?.Header.MaterialVersion ?? 0,
            floorStockLayananId = floorStockId,
            floorStockLayananName = floorStockName,
            depoFarmasiLayananId = depoFarmasiId,
            depoFarmasiLayananName = depoFarmasiName,
            slaHours,
            pendingDueAt,
            slaElapsedHours,
            slaBreached,
            finalizedAt = material?.Header.FinalizedAt is { Year: < 3000 } f ? (DateTime?)f : null,
            finalizedBy = material?.Header.FinalizedBy,
            overrideReason = material?.Header.OverrideReason,
            lines = materialLines
        };

        var pacuObj = new
        {
            dischargeOpId = opCase.DischargeOp?.DischargeOpId,
            dischargedDate = opCase.DischargeOp?.DischargedDate is { Year: < 3000 } dd ? (DateTime?)dd : null,
            destination = orderOp.PostOpCareUnit.ToString(),
            kamarTujuan = discharge?.KamarTujuan?.KamarName,
            kondisiPasien = discharge?.KondisiPasien.ToString(),
            postOpNote = discharge?.PostOpNote
        };

        var emrObj = new
        {
            emrReferenceId = opCase.EmrReferenceId,
            statusEmr = opCase.StatusEmr,
            earlyExitReason = opCase.EarlyExitReason,
            preOpClearanceId = preOp?.ClearanceId,
            preOpStatus = preOp?.ClearanceStatus.ToString(),
            emrSignOffStatus = preOp?.StatusSignOffOverrideEmr.ToString(),
            isCitoOverride = preOp?.ClearanceStatus == PreOpClearanceStatusEnum.EmergencyOverridden,
            dokterOverrideId = preOp?.DokterOverrideId
        };

        var isBillingClosed = tataRekening is not null && tataRekening.Status is TataRekeningStatusEnum.Closed
            or TataRekeningStatusEnum.Finalized
            or TataRekeningStatusEnum.Lunas;

        var billingObj = new
        {
            regId = opCase.Reg.RegId,
            statusBilling = opCase.StatusBilling,
            isBillingClosed,
            isMerged = !string.IsNullOrWhiteSpace(mergedTargetRegId) || mergedSourceRegIds.Count > 0,
            mergedTargetRegId,
            mergedSourceRegIds,
            effectiveBillingRegId = !string.IsNullOrWhiteSpace(mergedTargetRegId) ? mergedTargetRegId : opCase.Reg.RegId,
            regType = reg?.JenisReg.ToString(),
            jaminanName = reg?.TipeJaminan?.TipeJaminanName,
            postedTindakanCount = tindakanList.Count
        };

        return new KmoCockpitDetailResponse(
            OrderOpId: opCase.OrderOpId,
            RegId: opCase.Reg.RegId,
            State: state,
            MaterialStatus: materialStatus,
            AggregateVersion: aggregateVersion,
            Readiness: readiness,
            Schedule: scheduleObj,
            Team: teamObj,
            WhoChecklist: whoObj,
            Material: materialObj,
            Pacu: pacuObj,
            Emr: emrObj,
            Billing: billingObj,
            Workbench: workbenchObj,
            OrderOp: orderOpReadOnly,
            OrderOpResources: resources,
            Milestones: milestonesObj,
            Tariff: tariffObj,
            CorrelationId: correlationId);
    }

    private static IBrgKey BrgKey(string brgId) => new BrgKeyStub(brgId);

    private sealed record BrgKeyStub(string BrgId) : IBrgKey;
}

internal sealed class KmoCockpitComposer : IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    private readonly CancellationTokenSource _timeoutCts;
    private readonly CancellationToken _callerToken;
    private readonly string _correlationId;
    private readonly string _operation;
    private readonly ILogger _logger;

    public KmoCockpitComposer(
        KmoCockpitCompositionOptions options,
        string correlationId,
        string operation,
        ILogger logger,
        CancellationToken callerToken)
    {
        _semaphore = new SemaphoreSlim(Math.Max(1, options.MaxConcurrency));
        _timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(callerToken);
        if (options.Timeout > TimeSpan.Zero && options.Timeout != Timeout.InfiniteTimeSpan)
            _timeoutCts.CancelAfter(options.Timeout);
        _callerToken = callerToken;
        _correlationId = correlationId;
        _operation = operation;
        _logger = logger;
    }

    public async Task<T> RunAsync<T>(string dependencyName, Func<CancellationToken, T> action)
    {
        try
        {
            await _semaphore.WaitAsync(_timeoutCts.Token);
        }
        catch (OperationCanceledException) when (_timeoutCts.IsCancellationRequested && !_callerToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Cockpit dependency timeout waiting for concurrency slot. CorrelationId={CorrelationId}, Dependency={Dependency}, Operation={Operation}",
                _correlationId, dependencyName, _operation);
            throw new KmoBusinessException(
                "KMO_DEPENDENCY_TIMEOUT",
                $"Dependency {dependencyName} timeout saat memproses {_operation}.",
                504,
                new { dependency = dependencyName, correlationId = _correlationId, operation = _operation });
        }

        try
        {
            var result = await Task.Run(() => action(_timeoutCts.Token), _timeoutCts.Token)
                .WaitAsync(_timeoutCts.Token);
            if (_timeoutCts.IsCancellationRequested && !_callerToken.IsCancellationRequested)
            {
                // Bounded composition contract: a dependency that only completes
                // after the composition deadline must not leak late success.
                throw new OperationCanceledException(_timeoutCts.Token);
            }
            return result;
        }
        catch (KmoBusinessException)
        {
            throw;
        }
        catch (OperationCanceledException) when (_timeoutCts.IsCancellationRequested && !_callerToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Cockpit dependency timeout. CorrelationId={CorrelationId}, Dependency={Dependency}, Operation={Operation}",
                _correlationId, dependencyName, _operation);
            throw new KmoBusinessException(
                "KMO_DEPENDENCY_TIMEOUT",
                $"Dependency {dependencyName} timeout saat memproses {_operation}.",
                504,
                new { dependency = dependencyName, correlationId = _correlationId, operation = _operation });
        }
        catch (OperationCanceledException) when (_callerToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(
                ex,
                "Cockpit dependency timeout exception. CorrelationId={CorrelationId}, Dependency={Dependency}, Operation={Operation}",
                _correlationId, dependencyName, _operation);
            throw new KmoBusinessException(
                "KMO_DEPENDENCY_TIMEOUT",
                $"Dependency {dependencyName} timeout saat memproses {_operation}.",
                504,
                new { dependency = dependencyName, correlationId = _correlationId, operation = _operation });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Cockpit dependency failure. CorrelationId={CorrelationId}, Dependency={Dependency}, Operation={Operation}",
                _correlationId, dependencyName, _operation);
            throw new KmoBusinessException(
                "KMO_DEPENDENCY_FAILURE",
                $"Dependency {dependencyName} gagal saat memproses {_operation}: {ex.Message}",
                502,
                new { dependency = dependencyName, correlationId = _correlationId, operation = _operation });
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public static string ResolveCorrelationId(string? correlationId)
    {
        if (!string.IsNullOrWhiteSpace(correlationId))
            return correlationId.Trim();
        return Activity.Current?.Id ?? Guid.NewGuid().ToString("N");
    }

    public static KmoMaterialStatus ResolveMaterialStatus(string? materialTableStatus, string? opCaseMaterialStatus)
    {
        var raw = !string.IsNullOrWhiteSpace(materialTableStatus) ? materialTableStatus : opCaseMaterialStatus;
        if (string.IsNullOrWhiteSpace(raw))
            return KmoMaterialStatus.NoMaterial;

        return raw.Trim().ToUpperInvariant() switch
        {
            "NO_MATERIAL" or "NOMATERIAL" => KmoMaterialStatus.NoMaterial,
            "STAGED" => KmoMaterialStatus.Staged,
            "PENDING_MATERIAL_FINALIZATION" or "PENDINGMATERIALFINALIZATION" => KmoMaterialStatus.PendingMaterialFinalization,
            "FINALIZED" => KmoMaterialStatus.Finalized,
            "AMENDED" => KmoMaterialStatus.Amended,
            _ => Enum.TryParse<KmoMaterialStatus>(raw, true, out var parsed) ? parsed : KmoMaterialStatus.NoMaterial
        };
    }

    public static DateTime ResolveEffectiveDate(KmoCockpitCaseSource src)
    {
        if (src.RoomInDate.Year < 3000)
            return src.RoomInDate;
        if (src.ScheduledDate.Year < 3000)
            return src.ScheduledDate;
        if (src.PreferedDate.Year < 3000)
            return src.PreferedDate;
        return src.OrderDate;
    }

    public static DateTime ResolveSlaAnchor(KmoCockpitCaseSource src, DateTime fallbackDate)
    {
        if (src.DischargedDate.Year < 3000)
            return src.DischargedDate;
        if (src.FinishedDate.Year < 3000)
            return src.FinishedDate;
        if (src.RoomOutDate.Year < 3000)
            return src.RoomOutDate;
        return fallbackDate;
    }

    public static bool MatchesKeyword(KmoCockpitListItem item, string? dokterPengorderName, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return true;

        var term = keyword.Trim();
        return Contains(item.OrderOpId, term)
               || Contains(item.RegId, term)
               || Contains(item.PasienId, term)
               || Contains(item.PatientName, term)
               || Contains(item.NamaOperasi, term)
               || Contains(item.DokterOperatorName, term)
               || Contains(dokterPengorderName, term)
               || Contains(item.KamarName, term)
               || Contains(item.MergedTargetRegId, term)
               || (item.MergedSourceRegIds?.Any(s => Contains(s, term)) ?? false);
    }

    private static bool Contains(string? source, string term) =>
        !string.IsNullOrWhiteSpace(source) && source.Contains(term, StringComparison.OrdinalIgnoreCase);

    public static bool IsWhoChecklistComplete(string? json) => ParseWhoChecklist(json).IsComplete;

    public static (bool TimeOutComplete, bool SignOutComplete, bool GauzeAndInstrumentCountMatch, string? SpecimenReference, bool IsComplete) ParseWhoChecklist(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (false, false, false, null, false);

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return (false, false, false, null, false);

            var root = doc.RootElement;
            var timeOut = GetBool(root, "timeOutComplete");
            var signOut = GetBool(root, "signOutComplete");
            var gauze = GetBool(root, "gauzeAndInstrumentCountMatch");
            var specimen = GetString(root, "specimenReference");
            return (timeOut, signOut, gauze, specimen, timeOut && signOut && gauze);
        }
        catch (JsonException)
        {
            return (false, false, false, null, false);
        }
    }

    private static readonly JsonSerializerOptions CaseInsensitiveJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<KmoTeamMember> ParseActualTeam(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<KmoTeamMember>>(json, CaseInsensitiveJsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool GetBool(JsonElement root, string name)
    {
        foreach (var prop in root.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                return prop.Value.ValueKind == JsonValueKind.True;
        }
        return false;
    }

    private static string? GetString(JsonElement root, string name)
    {
        foreach (var prop in root.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase)
                && prop.Value.ValueKind == JsonValueKind.String)
            {
                return prop.Value.GetString();
            }
        }
        return null;
    }

    public void Dispose()
    {
        _timeoutCts.Dispose();
        _semaphore.Dispose();
    }
}
