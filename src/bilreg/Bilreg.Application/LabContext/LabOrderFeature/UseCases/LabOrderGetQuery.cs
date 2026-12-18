using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Application.LabContext.LabTestDefinitionFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using MediatR;
using Microsoft.Extensions.Options;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabOrderFeature.UseCases;

public record LabOrderGetQuery(string OrderId, string? LayananLabId = null) : IRequest<LabOrderGetResponse>, ILabOrderKey;

public record LabOrderGetResponse(
    string OrderId,
    string EmrOrderId,
    string OrderNo,
    int OrderSource,
    int LabOrderStatus,
    int LastBillingReleaseStatus,
    int OwareStatus,
    string RegId,
    string PatientId,
    string PatientName,
    DateTime BirthDate,
    string Gender,
    int AgeAtOrder,
    string ExecutionRegId,
    string DeferredReason,
    DateTime DeferredUntil,
    string BillingTindakanId,
    string BillingLastError,
    DateTime CollectedDate,
    string CollectedUserId,
    string CollectionNote,
    DateTime LastBillingReleaseCheckAt,
    string LastBillingReleaseCheckUserId,
    string LastBillingReleaseMessage,
    DateTime ReleasedDate,
    string ReleasedUserId,
    string ReleaseNote,
    string CancelledReason,
    DateTime CancelledDate,
    string CancelledUserId,
    string TerminationReason,
    DateTime TerminationDate,
    string TerminationUserId,
    bool IsVoided,
    IEnumerable<LabOrderItemResponse> Items,
    IEnumerable<LabOrderItemComponentResponse> ItemComponents,
    string DokterPerujukId = "",
    string DokterPerujukName = "",
    string LayananPerujukId = "",
    string LayananPerujukName = "",
    string ClinicalNote = "",
    int Urgency = 1,
    bool IsCito = false,
    string CrtDate = "",
    int ServiceType = 1,
    string PenjaminName = "",
    IEnumerable<LabOrderBomItemResponse>? BomItems = null);

public record LabOrderBomItemResponse(
    string BrgId,
    string BrgName,
    string SatuanBomId,
    decimal QtyBom,
    string SatuanKecilId,
    decimal QtyKecilRequested,
    decimal QtyAvailable,
    bool IsStockSufficient,
    decimal QtyKecilDeducted,
    string PakaiBrgId,
    bool IsVoid);

public record LabOrderItemResponse(
    int ItemNo,
    string TestDefinitionId,
    string LabTestCode,
    string LabTestName,
    string TarifId,
    string TarifCode,
    string TarifName,
    int TubeType,
    string SpecimenType,
    int RequiredTubeCount,
    int Urgency = 1,
    bool IsCito = false,
    decimal TarifPrice = 0,
    int ServiceType = 1,
    string DisciplineId = "",
    string DisciplineName = "",
    string TestGroupId = "",
    string TestGroupName = "",
    string? SpecimenId = null,
    string? SnomedSpecimenCode = null);

public record LabComponentTerminologyOptionResponse(
    string OptionValue,
    string OptionLabel,
    string TerminologyCode,
    string TerminologySystem);

public record LabOrderItemComponentResponse(
    int ItemNo,
    int ComponentNo,
    string ComponentId,
    string ComponentCode,
    string ComponentName,
    int ResultType,
    string Unit,
    string ReferenceRangeText,
    int SequenceNo,
    bool IsMandatory,
    string? LoincCode = null,
    string? LoincScale = null,
    IReadOnlyList<string>? OptionChoices = null,
    IReadOnlyList<LabComponentTerminologyOptionResponse>? TerminologyOptions = null,
    decimal? RefRangeLow = null,
    decimal? RefRangeHigh = null,
    decimal? CritLow = null,
    decimal? CritHigh = null);

public class LabOrderGetHandler : IRequestHandler<LabOrderGetQuery, LabOrderGetResponse>
{
    private readonly ILabOrderRepo _repo;
    private readonly INilaiTarifRepo? _nilaiTarifRepo;
    private readonly IRegRepo? _regRepo;
    private readonly ITindakanBarangRepo? _tindakanBarangRepo;
    private readonly IBrgRepo? _brgRepo;
    private readonly ILabOrderBomProcessor? _labOrderBomProcessor;
    private readonly IOptions<LabOptions>? _labOptions;
    private readonly ILabComponentMasterRepo? _componentMasterRepo;
    private readonly ILabTestDefinitionRepo? _testDefinitionRepo;
    private readonly ILabSpecimenMasterRepo? _specimenMasterRepo;

    public LabOrderGetHandler(
        ILabOrderRepo repo,
        INilaiTarifRepo? nilaiTarifRepo = null,
        IRegRepo? regRepo = null,
        ITindakanBarangRepo? tindakanBarangRepo = null,
        IBrgRepo? brgRepo = null,
        ILabOrderBomProcessor? labOrderBomProcessor = null,
        IOptions<LabOptions>? labOptions = null,
        ILabComponentMasterRepo? componentMasterRepo = null,
        ILabTestDefinitionRepo? testDefinitionRepo = null,
        ILabSpecimenMasterRepo? specimenMasterRepo = null)
    {
        _repo = repo;
        _nilaiTarifRepo = nilaiTarifRepo;
        _regRepo = regRepo;
        _tindakanBarangRepo = tindakanBarangRepo;
        _brgRepo = brgRepo;
        _labOrderBomProcessor = labOrderBomProcessor;
        _labOptions = labOptions;
        _componentMasterRepo = componentMasterRepo;
        _testDefinitionRepo = testDefinitionRepo;
        _specimenMasterRepo = specimenMasterRepo;
    }

    public Task<LabOrderGetResponse> Handle(LabOrderGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));

        var order = _repo.LoadEntity(request).GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        var testDefCache = new Dictionary<string, LabTestDefinitionModel?>(StringComparer.OrdinalIgnoreCase);
        var specimenCache = new Dictionary<string, LabSpecimenMasterModel?>(StringComparer.OrdinalIgnoreCase);

        var items = order.Items.Select(x =>
        {
            var (resolvedSpecimenId, resolvedSnomedCode) = ResolveSpecimenFallback(
                testDefCache,
                specimenCache,
                x.TestDefinitionId,
                x.TarifId,
                x.SpecimenId,
                x.SnomedSpecimenCode);

            return new LabOrderItemResponse(
                x.ItemNo,
                x.TestDefinitionId,
                x.LabTestCode,
                x.LabTestName,
                x.TarifId,
                x.TarifCode,
                x.TarifName,
                (int)x.TubeType,
                x.SpecimenType,
                x.RequiredTubeCount,
                (int)x.Urgency,
                x.IsCito,
                ResolveTarifPrice(order, x),
                (int)x.ServiceType,
                x.DisciplineId,
                x.DisciplineName,
                x.TestGroupId,
                x.TestGroupName,
                resolvedSpecimenId,
                resolvedSnomedCode);
        }).ToList();

        var masterCache = new Dictionary<string, LabComponentMasterModel?>(StringComparer.OrdinalIgnoreCase);

        var components = order.ItemComponents.Select(x =>
        {
            var master = ResolveComponentMaster(masterCache, x.ComponentId, x.ComponentCode);
            var activeOpts = master?.Options
                .Where(o => o.IsActive)
                .OrderBy(o => o.SequenceNo)
                .ToList();
            var optionChoices = activeOpts is { Count: > 0 }
                ? activeOpts.Select(o => o.OptionValue).ToList()
                : null;
            var terminologyOptions = activeOpts is { Count: > 0 }
                ? activeOpts.Select(o => new LabComponentTerminologyOptionResponse(
                    o.OptionValue,
                    o.OptionLabel,
                    o.TerminologyCode,
                    o.TerminologySystem)).ToList()
                : null;

            return new LabOrderItemComponentResponse(
                x.ItemNo,
                x.ComponentNo,
                x.ComponentId,
                x.ComponentCode,
                x.ComponentName,
                x.ResultType,
                x.Unit,
                x.ReferenceRangeText,
                x.SequenceNo,
                x.IsMandatory,
                string.IsNullOrWhiteSpace(x.LoincCode) ? master?.LoincCode : x.LoincCode,
                x.LoincScale?.ToString() ?? master?.LoincScale?.ToString(),
                optionChoices,
                terminologyOptions,
                x.RefRangeLow,
                x.RefRangeHigh,
                x.CritLow,
                x.CritHigh);
        }).ToList();

        var response = new LabOrderGetResponse(
            OrderId: order.OrderId,
            EmrOrderId: order.EmrOrderId,
            OrderNo: order.OrderNo,
            OrderSource: (int)order.OrderSource,
            LabOrderStatus: (int)order.LabOrderStatus,
            LastBillingReleaseStatus: (int)order.LastBillingReleaseStatus,
            OwareStatus: (int)order.OwareStatus,
            RegId: order.Patient.RegId,
            PatientId: order.Patient.PatientId,
            PatientName: order.Patient.PatientName,
            BirthDate: order.Patient.BirthDate,
            Gender: order.Patient.Gender,
            AgeAtOrder: order.Patient.AgeAtOrder,
            ExecutionRegId: order.ExecutionRegId,
            DeferredReason: order.DeferredInfo.Reason,
            DeferredUntil: order.DeferredInfo.Until,
            BillingTindakanId: order.BillingTindakanId,
            BillingLastError: order.BillingLastError,
            CollectedDate: order.CollectionInfo.CollectedDate,
            CollectedUserId: order.CollectionInfo.CollectedUserId,
            CollectionNote: order.CollectionInfo.CollectionNote,
            LastBillingReleaseCheckAt: order.LastBillingReleaseCheckAt,
            LastBillingReleaseCheckUserId: order.LastBillingReleaseCheckUserId,
            LastBillingReleaseMessage: order.LastBillingReleaseMessage,
            ReleasedDate: order.ReleasedDate,
            ReleasedUserId: order.ReleasedUserId,
            ReleaseNote: order.ReleaseNote,
            CancelledReason: order.CancelledReason,
            CancelledDate: order.CancelledDate,
            CancelledUserId: order.CancelledUserId,
            TerminationReason: order.TerminationReason,
            TerminationDate: order.TerminationDate,
            TerminationUserId: order.TerminationUserId,
            IsVoided: order.AuditTrail.IsVoided,
            Items: items,
            ItemComponents: components,
            DokterPerujukId: order.DokterPerujukId,
            DokterPerujukName: order.DokterPerujukName,
            LayananPerujukId: order.LayananPerujukId,
            LayananPerujukName: order.LayananPerujukName,
            ClinicalNote: order.ClinicalNote,
            Urgency: (int)order.Urgency,
            IsCito: order.IsCito,
            CrtDate: order.AuditTrail.Created.Timestamp == DateTime.MinValue
                ? ""
                : order.AuditTrail.Created.Timestamp.ToString("yyyy-MM-ddTHH:mm:ss"),
            ServiceType: (int)order.ServiceType,
            PenjaminName: ResolvePenjaminName(order),
            BomItems: ResolveBomItems(order, request.LayananLabId));

        return Task.FromResult(response);
    }

    private LabComponentMasterModel? ResolveComponentMaster(
        Dictionary<string, LabComponentMasterModel?> cache,
        string componentId,
        string componentCode)
    {
        if (_componentMasterRepo is null)
            return null;

        var key = !string.IsNullOrWhiteSpace(componentId) ? componentId : componentCode;
        if (string.IsNullOrWhiteSpace(key))
            return null;

        if (cache.TryGetValue(key, out var cached))
            return cached;

        LabComponentMasterModel? resolved = null;
        if (!string.IsNullOrWhiteSpace(componentId))
        {
            resolved = _componentMasterRepo.LoadEntity(LabComponentMasterModel.Key(componentId))
                .Match(onSome: m => m, onNone: () => null!);
        }

        if (resolved is null && !string.IsNullOrWhiteSpace(componentCode))
        {
            resolved = _componentMasterRepo.LoadByComponentCode(componentCode)
                .Match(onSome: m => m, onNone: () => null!);
        }

        cache[key] = resolved;
        return resolved;
    }

    private IReadOnlyList<LabOrderBomItemResponse> ResolveBomItems(LabOrderModel order, string? requestLayananLabId)
    {
        var realizedRows = _tindakanBarangRepo?.ListByTindakanId(order.OrderId)?.ToList();
        if (realizedRows is { Count: > 0 })
            return realizedRows.Select(MapRealizedBomItem).ToList();

        if (order.LabOrderStatus is LabOrderStatusEnum.Ordered or LabOrderStatusEnum.Deferred
            && _labOrderBomProcessor is not null)
        {
            var layananLabId = ResolveLayananLabId(requestLayananLabId);
            var previewItems = _labOrderBomProcessor.PreviewRequirements(order, layananLabId);
            return previewItems.Select(x => new LabOrderBomItemResponse(
                BrgId: x.BrgId,
                BrgName: x.BrgName,
                SatuanBomId: x.SatuanBomId,
                QtyBom: x.QtyBom,
                SatuanKecilId: x.SatuanKecilId,
                QtyKecilRequested: x.QtyKecilRequested,
                QtyAvailable: x.QtyAvailable,
                IsStockSufficient: x.IsStockSufficient,
                QtyKecilDeducted: 0m,
                PakaiBrgId: string.Empty,
                IsVoid: false)).ToList();
        }

        return [];
    }

    private string ResolveLayananLabId(string? requestLayananLabId)
    {
        if (!string.IsNullOrWhiteSpace(requestLayananLabId))
            return requestLayananLabId.Trim();

        var optionValue = _labOptions?.Value?.LayananLabId;
        if (!string.IsNullOrWhiteSpace(optionValue))
            return optionValue.Trim();

        throw new InvalidOperationException(
            "LayananLabId tidak ditemukan. Pilih Unit Lab pada workspace atau konfigurasi LabOptions:LayananLabId di appsettings.json.");
    }

    private LabOrderBomItemResponse MapRealizedBomItem(TindakanBarangType row)
    {
        var brgName = row.BrgName;
        if (string.IsNullOrWhiteSpace(brgName) && _brgRepo is not null && !string.IsNullOrWhiteSpace(row.BrgId))
        {
            var brgOpt = _brgRepo.LoadEntity(new BrgKey(row.BrgId));
            if (brgOpt.HasValue)
                brgName = brgOpt.Value.BrgName;
        }

        return new LabOrderBomItemResponse(
            BrgId: row.BrgId,
            BrgName: brgName,
            SatuanBomId: row.SatuanBomId,
            QtyBom: row.QtyBom,
            SatuanKecilId: row.SatuanKecilId,
            QtyKecilRequested: row.QtyKecilRequested,
            QtyAvailable: 0m,
            IsStockSufficient: true,
            QtyKecilDeducted: row.QtyKecilDeducted,
            PakaiBrgId: row.PakaiBrgId,
            IsVoid: row.IsVoid);
    }

    private sealed record BrgKey(string BrgId) : IBrgKey;

    
    private string ResolvePenjaminName(LabOrderModel order)
    {
        if (order.OrderSource == LabOrderSourceEnum.ExternalPatient)
            return "Umum / Pasien Luar";

        if (_regRepo is not null && !string.IsNullOrWhiteSpace(order.Patient.RegId))
        {
            try
            {
                var regOpt = _regRepo.LoadEntity(RegModel.Key(order.Patient.RegId));
                if (regOpt.HasValue && !string.IsNullOrWhiteSpace(regOpt.Value.TipeJaminan.TipeJaminanName) && regOpt.Value.TipeJaminan.TipeJaminanName != "-")
                {
                    return regOpt.Value.TipeJaminan.TipeJaminanName;
                }
            }
            catch
            {
                // Fail-safe default
            }
        }

        return string.Empty;
    }

    private decimal ResolveTarifPrice(LabOrderModel order, LabOrderItemModel item)
    {
        if (_nilaiTarifRepo is null || string.IsNullOrWhiteSpace(item.TarifId))
            return 0m;

        try
        {
            var tarifKey = TarifType.Key(item.TarifId);

            if (_regRepo is not null && !string.IsNullOrWhiteSpace(order.Patient.RegId))
            {
                var regOpt = _regRepo.LoadEntity(RegModel.Key(order.Patient.RegId));
                if (regOpt.HasValue)
                {
                    var reg = regOpt.Value;
                    var tipeTarifId = reg.JenisReg == JenisRegEnum.RegInap ? "RI" : "RJ";
                    var tipeTarifKey = TipeTarifType.Key(tipeTarifId);
                    var nilaiTarifKey = NilaiTarifType.KeyComposite(tarifKey, tipeTarifKey, reg.Kelas);
                    var nilaiOpt = _nilaiTarifRepo.LoadEntity(nilaiTarifKey);
                    if (nilaiOpt.HasValue)
                        return nilaiOpt.Value.Nilai;
                }
            }

            var defaultKey = NilaiTarifType.KeyComposite(
                tarifKey,
                TipeTarifType.Key("UMUM"),
                KelasType.Key("III"));
            var defaultOpt = _nilaiTarifRepo.LoadEntity(defaultKey);
            if (defaultOpt.HasValue)
                return defaultOpt.Value.Nilai;

            var fallbackKey = NilaiTarifType.KeyComposite(
                tarifKey,
                TipeTarifType.Default,
                KelasType.Default);
            var fallbackOpt = _nilaiTarifRepo.LoadEntity(fallbackKey);
            if (fallbackOpt.HasValue)
                return fallbackOpt.Value.Nilai;

            var firstActiveOpt = _nilaiTarifRepo.LoadFirstActiveRate(tarifKey);
            if (firstActiveOpt.HasValue)
                return firstActiveOpt.Value.Nilai;
        }
        catch
        {
            // Fail-safe default
        }

        return 0m;
    }

    private (string? SpecimenId, string? SnomedSpecimenCode) ResolveSpecimenFallback(
        Dictionary<string, LabTestDefinitionModel?> testDefCache,
        Dictionary<string, LabSpecimenMasterModel?> specimenCache,
        string testDefinitionId,
        string tarifId,
        string? existingSpecimenId,
        string? existingSnomedCode)
    {
        if (!string.IsNullOrWhiteSpace(existingSpecimenId) && !string.IsNullOrWhiteSpace(existingSnomedCode))
            return (existingSpecimenId, existingSnomedCode);

        var specimenId = existingSpecimenId;
        if (string.IsNullOrWhiteSpace(specimenId) && _testDefinitionRepo is not null)
        {
            var cacheKey = !string.IsNullOrWhiteSpace(testDefinitionId) ? testDefinitionId : tarifId;
            if (!string.IsNullOrWhiteSpace(cacheKey))
            {
                if (!testDefCache.TryGetValue(cacheKey, out var testDef))
                {
                    testDef = !string.IsNullOrWhiteSpace(testDefinitionId)
                        ? _testDefinitionRepo.LoadEntity(LabTestDefinitionModel.Key(testDefinitionId))
                            .Match(onSome: m => m, onNone: () => null!)
                        : null;
                    if (testDef is null && !string.IsNullOrWhiteSpace(tarifId))
                    {
                        testDef = _testDefinitionRepo.LoadActiveByTarifId(tarifId)
                            .Match(onSome: m => m, onNone: () => null!);
                    }
                    testDefCache[cacheKey] = testDef;
                }
                specimenId = testDef?.SpecimenId;
            }
        }

        var snomedCode = existingSnomedCode;
        if (string.IsNullOrWhiteSpace(snomedCode) && !string.IsNullOrWhiteSpace(specimenId) && _specimenMasterRepo is not null)
        {
            if (!specimenCache.TryGetValue(specimenId, out var specimen))
            {
                specimen = _specimenMasterRepo.LoadEntity(LabSpecimenMasterModel.Key(specimenId))
                    .Match(onSome: m => m, onNone: () => null!);
                specimenCache[specimenId] = specimen;
            }
            snomedCode = specimen?.SnomedCode;
        }

        return (
            string.IsNullOrWhiteSpace(specimenId) ? null : specimenId,
            string.IsNullOrWhiteSpace(snomedCode) ? null : snomedCode);
    }
}
