using System.Text.Json;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

internal static class KmoMaterialMappingHelper
{
    public static List<OperationMaterialLineModel> MapLines(
        string materialId,
        IReadOnlyList<KmoMaterialLine> lines,
        IKmoConfigResolver? configResolver,
        bool generateNewLineIds = false)
    {
        var floorStock = configResolver?.ResolveFloorStockLayananId() ?? string.Empty;
        var depoFarmasi = configResolver?.ResolveDepoFarmasiLayananId() ?? string.Empty;

        var result = new List<OperationMaterialLineModel>(lines.Count);
        foreach (var line in lines)
        {
            var isBlood = line.IsBlood ||
                          string.Equals(KmoMaterialTypes.Normalize(line.MaterialType), KmoMaterialTypes.Blood, StringComparison.OrdinalIgnoreCase);

            var lineType = isBlood ? KmoMaterialLineTypes.Blood : KmoMaterialLineTypes.Inventory;
            var materialType = isBlood ? KmoMaterialTypes.Blood : KmoMaterialTypes.Normalize(line.MaterialType);
            var classification = KmoMaterialCostClassifications.Normalize(line.Classification);

            var sourceServiceId = line.SourceServiceId?.Trim() ?? string.Empty;
            if (!isBlood && string.IsNullOrWhiteSpace(sourceServiceId))
            {
                sourceServiceId = classification == KmoMaterialCostClassifications.TagihPasien && !string.IsNullOrWhiteSpace(depoFarmasi)
                    ? depoFarmasi
                    : floorStock;
            }

            var lineId = generateNewLineIds || string.IsNullOrWhiteSpace(line.LineId)
                ? Ulid.NewUlid().ToString()
                : line.LineId.Trim();

            var physicalTglEd = line.PhysicalTglEd.HasValue
                ? line.PhysicalTglEd.Value.ToDateTime(TimeOnly.MinValue)
                : OperationMaterialLineModel.DefaultDate;

            result.Add(new OperationMaterialLineModel(
                materialLineId: lineId,
                materialId: materialId,
                lineType: lineType,
                materialType: materialType,
                brgId: line.BrgId?.Trim() ?? string.Empty,
                quantity: line.PhysicalPackageQuantity,
                costClassification: classification,
                sourceServiceId: sourceServiceId,
                physicalNoBatch: line.PhysicalNoBatch?.Trim() ?? string.Empty,
                physicalTglEd: physicalTglEd,
                bloodComponent: line.BloodComponent?.Trim() ?? string.Empty,
                bloodBagNumber: line.BloodBagNumber?.Trim() ?? string.Empty));
        }

        return result;
    }

    public static async Task<(IReadOnlyList<string> PakaiBrgIds, IReadOnlyList<string> PenjualanIds)> PostActiveLinesAsync(
        OperationMaterialStagingModel staging,
        IReadOnlyList<OperationMaterialLineModel> linesToPost,
        OrderOpModel orderOp,
        OpCaseModel opCase,
        string actorId,
        DateTime now,
        IKmoMaterialPostingPort postingPort,
        CancellationToken cancellationToken)
    {
        var pakaiBrgIds = new List<string>();
        var penjualanIds = new List<string>();

        var unpostedInventory = linesToPost.Where(x => !x.IsBlood && !x.IsPosted).ToList();
        var bloodLines = linesToPost.Where(x => x.IsBlood && !x.IsPosted).ToList();

        // Path 1: BIAYA_RS -> PakaiBrg (PK) grouped by SourceServiceId
        var rsGroups = unpostedInventory
            .Where(x => x.CostClassification == KmoMaterialCostClassifications.BiayaRs)
            .GroupBy(x => x.SourceServiceId, StringComparer.OrdinalIgnoreCase);

        foreach (var group in rsGroups)
        {
            var items = group.Select(line => new KmoPakaiBrgLineRequest(
                MaterialLineId: line.MaterialLineId,
                BrgId: line.BrgId,
                Qty: line.Quantity,
                TglEd: line.PhysicalTglEd.Year < 3000 ? line.PhysicalTglEd : null,
                KeteranganItem: $"KMO {opCase.OrderOpId} ({line.MaterialType})")).ToList();

            var postResult = await postingPort.PostPakaiBrgAsync(
                layananId: group.Key,
                actorId: actorId,
                keterangan: $"Pemakaian Material Operasi {opCase.OrderOpId}",
                items: items,
                cancellationToken: cancellationToken);

            pakaiBrgIds.Add(postResult.PakaiBrgId);
            foreach (var line in group)
                line.MarkPosted(KmoTargetStockLayers.Pk, postResult.PakaiBrgId);
        }

        // Path 2: TAGIH_PASIEN -> Direct Sale (DU) + TRK billing grouped by SourceServiceId
        var chargeGroups = unpostedInventory
            .Where(x => x.CostClassification == KmoMaterialCostClassifications.TagihPasien)
            .GroupBy(x => x.SourceServiceId, StringComparer.OrdinalIgnoreCase);

        var dokterId = !string.IsNullOrWhiteSpace(orderOp.DokterPengorder?.PpaId) && orderOp.DokterPengorder.PpaId != "-"
            ? orderOp.DokterPengorder.PpaId
            : actorId;

        foreach (var group in chargeGroups)
        {
            foreach (var line in group)
                await postingPort.EnsureStockAvailableAsync(line.BrgId, group.Key, line.Quantity, cancellationToken);

            var items = group.Select(line => new KmoDirectSaleLineRequest(
                MaterialLineId: line.MaterialLineId,
                BrgId: line.BrgId,
                Qty: line.Quantity)).ToList();

            var penjualanId = await postingPort.PostDirectSaleAsync(
                regId: opCase.Reg.RegId,
                dokterId: dokterId,
                layananId: group.Key,
                actorId: actorId,
                transactionDate: now,
                items: items,
                cancellationToken: cancellationToken);

            penjualanIds.Add(penjualanId);
            foreach (var line in group)
                line.MarkPosted(KmoTargetStockLayers.Du, penjualanId);
        }

        // Path 3: Blood realization -> non-inventory only (never calls StockLedger)
        foreach (var blood in bloodLines)
        {
            var bloodRef = string.IsNullOrWhiteSpace(blood.BloodBagNumber)
                ? $"BLOOD:{blood.MaterialLineId}"
                : $"BLOOD:{blood.BloodBagNumber}";
            blood.MarkPosted(KmoTargetStockLayers.NonInventory, bloodRef);
        }

        return (pakaiBrgIds, penjualanIds);
    }

    public static async Task<IReadOnlyList<string>> ReversePostedLinesAsync(
        IReadOnlyList<OperationMaterialLineModel> postedLines,
        string actorId,
        string reason,
        DateTime now,
        IKmoMaterialPostingPort postingPort,
        CancellationToken cancellationToken)
    {
        var reversedRefs = new List<string>();
        var activePosted = postedLines.Where(x => x.IsPosted && !x.IsReversed).ToList();

        var pkRefs = activePosted
            .Where(x => x.TargetStockLayer == KmoTargetStockLayers.Pk && !string.IsNullOrWhiteSpace(x.PostingReference))
            .Select(x => x.PostingReference)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var pkRef in pkRefs)
        {
            await postingPort.VoidPakaiBrgAsync(pkRef, actorId, reason, cancellationToken);
            reversedRefs.Add($"REV:{pkRef}");
        }

        var duRefs = activePosted
            .Where(x => x.TargetStockLayer == KmoTargetStockLayers.Du && !string.IsNullOrWhiteSpace(x.PostingReference))
            .Select(x => x.PostingReference)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var duRef in duRefs)
        {
            await postingPort.VoidDirectSaleAsync(duRef, actorId, reason, now, cancellationToken);
            reversedRefs.Add($"REV:{duRef}");
        }

        foreach (var line in activePosted)
        {
            var revRef = string.IsNullOrWhiteSpace(line.PostingReference)
                ? $"REV:{line.MaterialLineId}"
                : $"REV:{line.PostingReference}";
            line.MarkReversed(revRef);
        }

        return reversedRefs;
    }

    public static async Task EnsureBillingUnlockedAsync(
        IBillingLockValidationService billingLockService,
        string regId,
        CancellationToken cancellationToken)
    {
        try
        {
            await billingLockService.EnsureCanModifyBillingAsync(regId, cancellationToken);
        }
        catch (KmoBusinessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new KmoBusinessException(
                "KMO_BILLING_LOCKED",
                ex.Message,
                409,
                new { regId });
        }
    }

    public static KmoOperationResponse BuildMaterialResponse(
        OpCaseModel opCase,
        OperationMaterialStagingModel staging,
        IReadOnlyList<string>? pakaiBrgIds = null,
        IReadOnlyList<string>? penjualanIds = null)
    {
        return new KmoOperationResponse(
            OrderOpId: opCase.OrderOpId,
            State: (KmoOperationState)opCase.OrderOpState,
            RoomIn: opCase.RoomInDate,
            RoomOut: opCase.RoomOutDate,
            AggregateVersion: opCase.AggregateVersion,
            StatusEmr: opCase.StatusEmr,
            StatusBilling: opCase.StatusBilling,
            StatusMaterialUsage: opCase.StatusMaterialUsage,
            FromIdempotency: false,
            MaterialId: staging.MaterialId,
            MaterialVersion: staging.MaterialVersion,
            PostedPakaiBrgIds: pakaiBrgIds,
            PostedPenjualanIds: penjualanIds);
    }

    public static void AppendMaterialAudit(
        IOperativeProcedureAuditRepo auditRepo,
        ITglJamProvider tglJamProvider,
        string orderOpId,
        string materialId,
        string action,
        KmoCommandContext context,
        long version,
        KmoOperationResponse response,
        string? reasonOverride = null,
        string? postingReference = null)
    {
        auditRepo.Append(new OperativeProcedureAuditEntry(
            AuditId: Ulid.NewUlid().ToString(),
            OrderOpId: orderOpId,
            MaterialId: materialId,
            Action: action,
            ActorId: context.ActorId,
            OccurredAt: tglJamProvider.Now,
            Reason: reasonOverride ?? context.Audit.Reason ?? string.Empty,
            IdempotencyKey: context.IdempotencyKey,
            AggregateVersion: version,
            PostingReference: postingReference ?? string.Empty,
            Payload: JsonSerializer.Serialize(response)));
    }
}

public sealed class KmoMaterialStageHandler : IRequestHandler<KmoMaterialStageCommand, KmoOperationResponse>
{
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperationMaterialStagingRepo _materialRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoConfigResolver _configResolver;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoMaterialStageHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperationMaterialStagingRepo materialRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoConfigResolver configResolver,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _materialRepo = materialRepo;
        _auditRepo = auditRepo;
        _configResolver = configResolver;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoOperationResponse> Handle(KmoMaterialStageCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, "MATERIAL_STAGE", request.Context);
        if (cached is not null)
            return Task.FromResult(cached);

        var staging = _materialRepo.LoadByOrderOpId(request.OrderOpId)
            .Match(
                onSome: m => m,
                onNone: () => OperationMaterialStagingModel.CreateNew(
                    orderOp.OrderOpId,
                    opCase.Reg.RegId,
                    orderOp.OrderOpId));

        var mappedLines = KmoMaterialMappingHelper.MapLines(
            staging.MaterialId,
            request.Lines ?? [],
            _configResolver);

        staging.StageLines(mappedLines);
        opCase.UpdateMaterialStatus(staging.MaterialStatus);

        var response = KmoMaterialMappingHelper.BuildMaterialResponse(opCase, staging);

        using var trans = TransHelper.NewScope();
        _materialRepo.SaveChanges(staging);
        _opCaseRepo.SaveChanges(opCase);
        KmoMaterialMappingHelper.AppendMaterialAudit(
            _auditRepo, _tglJamProvider, orderOp.OrderOpId, staging.MaterialId,
            "MATERIAL_STAGE", request.Context, opCase.AggregateVersion, response);
        trans.Complete();

        return Task.FromResult(response);
    }
}

public sealed class KmoMaterialFinalizeHandler : IRequestHandler<KmoMaterialFinalizeCommand, KmoOperationResponse>
{
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperationMaterialStagingRepo _materialRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoMaterialPostingPort _postingPort;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoMaterialFinalizeHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperationMaterialStagingRepo materialRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoMaterialPostingPort postingPort,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _materialRepo = materialRepo;
        _auditRepo = auditRepo;
        _postingPort = postingPort;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<KmoOperationResponse> Handle(KmoMaterialFinalizeCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, "MATERIAL_FINALIZE", request.Context);
        if (cached is not null)
            return cached;

        var staging = _materialRepo.LoadByOrderOpId(request.OrderOpId)
            .Match(
                onSome: m => m,
                onNone: () => throw new KmoBusinessException(
                    KmoErrorCodes.MaterialNotFinalized,
                    "Belum ada material yang distaging untuk operasi ini.",
                    422));

        staging.ValidateForFinalize();

        var now = _tglJamProvider.Now;

        using var trans = TransHelper.NewScope();

        var (pakaiBrgIds, penjualanIds) = await KmoMaterialMappingHelper.PostActiveLinesAsync(
            staging,
            staging.ActiveLines,
            orderOp,
            opCase,
            request.Context.ActorId,
            now,
            _postingPort,
            cancellationToken);

        staging.MarkFinalized(request.Context.ActorId, now);
        opCase.UpdateMaterialStatus(staging.MaterialStatus);

        var response = KmoMaterialMappingHelper.BuildMaterialResponse(
            opCase, staging, pakaiBrgIds, penjualanIds);

        var allRefs = string.Join(",", pakaiBrgIds.Concat(penjualanIds));

        _materialRepo.SaveChanges(staging);
        _opCaseRepo.SaveChanges(opCase);
        KmoMaterialMappingHelper.AppendMaterialAudit(
            _auditRepo, _tglJamProvider, orderOp.OrderOpId, staging.MaterialId,
            "MATERIAL_FINALIZE", request.Context, opCase.AggregateVersion, response,
            postingReference: allRefs);

        trans.Complete();
        return response;
    }
}

public sealed class KmoMaterialAmendHandler : IRequestHandler<KmoMaterialAmendCommand, KmoOperationResponse>
{
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperationMaterialStagingRepo _materialRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoConfigResolver _configResolver;
    private readonly IKmoMaterialPostingPort _postingPort;
    private readonly IBillingLockValidationService _billingLockService;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoMaterialAmendHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperationMaterialStagingRepo materialRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoConfigResolver configResolver,
        IKmoMaterialPostingPort postingPort,
        IBillingLockValidationService billingLockService,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _materialRepo = materialRepo;
        _auditRepo = auditRepo;
        _configResolver = configResolver;
        _postingPort = postingPort;
        _billingLockService = billingLockService;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<KmoOperationResponse> Handle(KmoMaterialAmendCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, "MATERIAL_AMEND", request.Context);
        if (cached is not null)
            return cached;

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new KmoBusinessException("KMO_INVALID_REASON", "Alasan amendment material wajib diisi.", 422);

        if (request.Lines is null || request.Lines.Count == 0)
            throw new KmoBusinessException(KmoErrorCodes.MaterialNotFinalized, "Amendment wajib menyertakan minimal satu baris material.", 422);

        await KmoMaterialMappingHelper.EnsureBillingUnlockedAsync(_billingLockService, opCase.Reg.RegId, cancellationToken);

        var staging = _materialRepo.LoadByOrderOpId(request.OrderOpId)
            .Match(
                onSome: m => m,
                onNone: () => throw new KmoBusinessException(
                    KmoErrorCodes.MaterialNotFinalized,
                    "Data material operasi tidak ditemukan.",
                    422));

        if (staging.MaterialStatus is not (KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Amendment hanya dapat dilakukan pada material berstatus Finalized atau Amended. Status saat ini: '{staging.MaterialStatus}'.",
                409);
        }

        // Validate new lines before reversing previous postings
        var newLines = KmoMaterialMappingHelper.MapLines(
            staging.MaterialId, request.Lines, _configResolver, generateNewLineIds: true);
        foreach (var line in newLines)
        {
            line.ValidateForStaging();
            line.ValidateTraceability();
        }

        var now = _tglJamProvider.Now;

        using var trans = TransHelper.NewScope();

        // 1. Reversal-before-repost
        await KmoMaterialMappingHelper.ReversePostedLinesAsync(
            staging.ActiveLines,
            request.Context.ActorId,
            request.Reason.Trim(),
            now,
            _postingPort,
            cancellationToken);

        // 2. Repost new lines
        var (pakaiBrgIds, penjualanIds) = await KmoMaterialMappingHelper.PostActiveLinesAsync(
            staging,
            newLines,
            orderOp,
            opCase,
            request.Context.ActorId,
            now,
            _postingPort,
            cancellationToken);

        staging.ApplyAmendment(newLines, request.Context.ActorId, now);
        opCase.UpdateMaterialStatus(staging.MaterialStatus);

        var response = KmoMaterialMappingHelper.BuildMaterialResponse(
            opCase, staging, pakaiBrgIds, penjualanIds);
        var allRefs = string.Join(",", pakaiBrgIds.Concat(penjualanIds));

        _materialRepo.SaveChanges(staging);
        _opCaseRepo.SaveChanges(opCase);
        KmoMaterialMappingHelper.AppendMaterialAudit(
            _auditRepo, _tglJamProvider, orderOp.OrderOpId, staging.MaterialId,
            "MATERIAL_AMEND", request.Context, opCase.AggregateVersion, response,
            reasonOverride: request.Reason.Trim(),
            postingReference: allRefs);

        trans.Complete();
        return response;
    }
}

public sealed class KmoMaterialReversalHandler : IRequestHandler<KmoMaterialReversalCommand, KmoOperationResponse>
{
    private readonly IOpCaseRepo _opCaseRepo;
    private readonly IOrderOpRepo _orderOpRepo;
    private readonly IOperationMaterialStagingRepo _materialRepo;
    private readonly IOperativeProcedureAuditRepo _auditRepo;
    private readonly IKmoMaterialPostingPort _postingPort;
    private readonly IBillingLockValidationService _billingLockService;
    private readonly ITglJamProvider _tglJamProvider;

    public KmoMaterialReversalHandler(
        IOpCaseRepo opCaseRepo,
        IOrderOpRepo orderOpRepo,
        IOperationMaterialStagingRepo materialRepo,
        IOperativeProcedureAuditRepo auditRepo,
        IKmoMaterialPostingPort postingPort,
        IBillingLockValidationService billingLockService,
        ITglJamProvider tglJamProvider)
    {
        _opCaseRepo = opCaseRepo;
        _orderOpRepo = orderOpRepo;
        _materialRepo = materialRepo;
        _auditRepo = auditRepo;
        _postingPort = postingPort;
        _billingLockService = billingLockService;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<KmoOperationResponse> Handle(KmoMaterialReversalCommand request, CancellationToken cancellationToken)
    {
        var (orderOp, opCase, cached) = KmoCommandGuards.Prepare(
            _opCaseRepo, _orderOpRepo, _auditRepo, request.OrderOpId, "MATERIAL_REVERSAL", request.Context);
        if (cached is not null)
            return cached;

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new KmoBusinessException("KMO_INVALID_REASON", "Alasan reversal material wajib diisi.", 422);

        await KmoMaterialMappingHelper.EnsureBillingUnlockedAsync(_billingLockService, opCase.Reg.RegId, cancellationToken);

        var staging = _materialRepo.LoadByOrderOpId(request.OrderOpId)
            .Match(
                onSome: m => m,
                onNone: () => throw new KmoBusinessException(
                    KmoErrorCodes.MaterialNotFinalized,
                    "Data material operasi tidak ditemukan.",
                    422));

        if (staging.MaterialStatus is not (KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Reversal hanya dapat dilakukan pada material berstatus Finalized atau Amended. Status saat ini: '{staging.MaterialStatus}'.",
                409);
        }

        var now = _tglJamProvider.Now;

        using var trans = TransHelper.NewScope();

        var reversedRefs = await KmoMaterialMappingHelper.ReversePostedLinesAsync(
            staging.ActiveLines,
            request.Context.ActorId,
            request.Reason.Trim(),
            now,
            _postingPort,
            cancellationToken);

        staging.MarkReversed();
        opCase.UpdateMaterialStatus(staging.MaterialStatus);

        var response = KmoMaterialMappingHelper.BuildMaterialResponse(opCase, staging);

        _materialRepo.SaveChanges(staging);
        _opCaseRepo.SaveChanges(opCase);
        KmoMaterialMappingHelper.AppendMaterialAudit(
            _auditRepo, _tglJamProvider, orderOp.OrderOpId, staging.MaterialId,
            "MATERIAL_REVERSAL", request.Context, opCase.AggregateVersion, response,
            reasonOverride: request.Reason.Trim(),
            postingReference: string.Join(",", reversedRefs));

        trans.Complete();
        return response;
    }
}
