using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public static class KmoMaterialTypes
{
    public const string Bmhp = "BMHP";
    public const string Anesthetic = "ANESTHETIC";
    public const string Narcotic = "NARCOTIC";
    public const string Implant = "IMPLANT";
    public const string Blood = "BLOOD";

    private static readonly HashSet<string> ValidTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Bmhp, Anesthetic, Narcotic, Implant, Blood
    };

    private static readonly HashSet<string> TraceabilityRequiredTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Anesthetic, Narcotic, Implant
    };

    public static string Normalize(string? materialType) =>
        (materialType ?? string.Empty).Trim().ToUpperInvariant();

    public static bool IsValid(string? materialType) =>
        ValidTypes.Contains(Normalize(materialType));

    public static bool RequiresPhysicalTraceability(string? materialType) =>
        TraceabilityRequiredTypes.Contains(Normalize(materialType));
}

public static class KmoMaterialCostClassifications
{
    public const string BiayaRs = "BIAYA_RS";
    public const string TagihPasien = "TAGIH_PASIEN";

    public static string Normalize(string? classification)
    {
        var normalized = (classification ?? string.Empty).Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(normalized) ? BiayaRs : normalized;
    }

    public static bool IsValid(string? classification) =>
        classification is BiayaRs or TagihPasien;
}

public static class KmoMaterialLineTypes
{
    public const string Inventory = "INVENTORY";
    public const string Blood = "BLOOD";
}

public static class KmoTargetStockLayers
{
    public const string Pk = "PK";
    public const string Du = "DU";
    public const string NonInventory = "NON_INVENTORY";
}

public static class KmoMaterialStatusDb
{
    public const string NoMaterial = "NO_MATERIAL";
    public const string Staged = "STAGED";
    public const string PendingMaterialFinalization = "PENDING_MATERIAL_FINALIZATION";
    public const string Finalized = "FINALIZED";
    public const string Amended = "AMENDED";
}

public sealed class OperationMaterialLineModel
{
    public static readonly DateTime DefaultDate = new(3000, 1, 1);

    public OperationMaterialLineModel(
        string materialLineId,
        string materialId,
        string lineType,
        string materialType,
        string brgId,
        decimal quantity,
        string costClassification,
        string sourceServiceId,
        string physicalNoBatch,
        DateTime physicalTglEd,
        string stockBatchId = "",
        string targetStockLayer = "",
        string postingReference = "",
        string reversalReference = "",
        long lineVersion = 1,
        bool isPosted = false,
        string bloodComponent = "",
        string bloodBagNumber = "")
    {
        MaterialLineId = materialLineId;
        MaterialId = materialId;
        LineType = lineType;
        MaterialType = KmoMaterialTypes.Normalize(materialType);
        BrgId = brgId ?? string.Empty;
        Quantity = quantity;
        CostClassification = KmoMaterialCostClassifications.Normalize(costClassification);
        SourceServiceId = sourceServiceId ?? string.Empty;
        PhysicalNoBatch = physicalNoBatch ?? string.Empty;
        PhysicalTglEd = physicalTglEd == default ? DefaultDate : physicalTglEd;
        StockBatchId = stockBatchId ?? string.Empty;
        TargetStockLayer = targetStockLayer ?? string.Empty;
        PostingReference = postingReference ?? string.Empty;
        ReversalReference = reversalReference ?? string.Empty;
        LineVersion = lineVersion >= 0 ? lineVersion : 0;
        IsPosted = isPosted;
        BloodComponent = bloodComponent ?? string.Empty;
        BloodBagNumber = bloodBagNumber ?? string.Empty;
    }

    public string MaterialLineId { get; }
    public string MaterialId { get; }
    public string LineType { get; }
    public string MaterialType { get; }
    public string BrgId { get; }
    public decimal Quantity { get; }
    public string CostClassification { get; }
    public string SourceServiceId { get; }
    public string PhysicalNoBatch { get; }
    public DateTime PhysicalTglEd { get; }
    public string StockBatchId { get; private set; }
    public string TargetStockLayer { get; private set; }
    public string PostingReference { get; private set; }
    public string ReversalReference { get; private set; }
    public long LineVersion { get; private set; }
    public bool IsPosted { get; private set; }
    public string BloodComponent { get; }
    public string BloodBagNumber { get; }

    public bool IsBlood =>
        string.Equals(LineType, KmoMaterialLineTypes.Blood, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(MaterialType, KmoMaterialTypes.Blood, StringComparison.OrdinalIgnoreCase);
    public bool IsReversed => !string.IsNullOrWhiteSpace(ReversalReference);

    public static OperationMaterialLineModel CreateInventoryLine(
        string materialId,
        string materialType,
        string brgId,
        decimal quantity,
        string costClassification,
        string sourceServiceId,
        string physicalNoBatch = "",
        DateTime physicalTglEd = default,
        string? materialLineId = null) =>
        new(
            materialLineId: string.IsNullOrWhiteSpace(materialLineId) ? Ulid.NewUlid().ToString() : materialLineId,
            materialId: materialId,
            lineType: KmoMaterialLineTypes.Inventory,
            materialType: materialType,
            brgId: brgId,
            quantity: quantity,
            costClassification: costClassification,
            sourceServiceId: sourceServiceId,
            physicalNoBatch: physicalNoBatch,
            physicalTglEd: physicalTglEd);

    public static OperationMaterialLineModel CreateBloodLine(
        string materialId,
        decimal quantity,
        string bloodComponent,
        string bloodBagNumber,
        string? materialLineId = null) =>
        new(
            materialLineId: string.IsNullOrWhiteSpace(materialLineId) ? Ulid.NewUlid().ToString() : materialLineId,
            materialId: materialId,
            lineType: KmoMaterialLineTypes.Blood,
            materialType: KmoMaterialTypes.Blood,
            brgId: string.Empty,
            quantity: quantity,
            costClassification: KmoMaterialCostClassifications.BiayaRs,
            sourceServiceId: string.Empty,
            physicalNoBatch: string.Empty,
            physicalTglEd: DefaultDate,
            targetStockLayer: KmoTargetStockLayers.NonInventory,
            bloodComponent: bloodComponent,
            bloodBagNumber: bloodBagNumber);

    public bool RequiresPhysicalTraceability() =>
        !IsBlood && KmoMaterialTypes.RequiresPhysicalTraceability(MaterialType);

    public void ValidateForStaging()
    {
        if (!KmoMaterialTypes.IsValid(MaterialType))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_MATERIAL_TYPE",
                $"Tipe material '{MaterialType}' tidak valid.",
                422,
                new { lineId = MaterialLineId, materialType = MaterialType });
        }

        if (Quantity <= 0)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_MATERIAL_QTY",
                $"Kuantitas material pada baris '{MaterialLineId}' harus lebih dari 0.",
                422,
                new { lineId = MaterialLineId, quantity = Quantity });
        }

        if (IsBlood)
        {
            if (string.IsNullOrWhiteSpace(BloodComponent) && string.IsNullOrWhiteSpace(BloodBagNumber))
            {
                throw new KmoBusinessException(
                    "KMO_INVALID_BLOOD_LINE",
                    "Baris realisasi darah wajib menyertakan komponen atau nomor kantong darah.",
                    422,
                    new { lineId = MaterialLineId });
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(BrgId))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_MATERIAL_ITEM",
                $"BrgId wajib diisi pada baris material '{MaterialLineId}'.",
                422,
                new { lineId = MaterialLineId });
        }

        if (!KmoMaterialCostClassifications.IsValid(CostClassification))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_CLASSIFICATION",
                $"Klasifikasi biaya '{CostClassification}' tidak valid. Gunakan BIAYA_RS atau TAGIH_PASIEN.",
                422,
                new { lineId = MaterialLineId, classification = CostClassification });
        }

        if (string.IsNullOrWhiteSpace(SourceServiceId))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STOCK_LOCATION",
                $"Lokasi stok sumber wajib diisi untuk barang '{BrgId}'.",
                422,
                new { lineId = MaterialLineId, brgId = BrgId });
        }
    }

    public void ValidateTraceability()
    {
        if (!RequiresPhysicalTraceability())
            return;

        var hasBatch = !string.IsNullOrWhiteSpace(PhysicalNoBatch);
        var hasExpiry = PhysicalTglEd != default && PhysicalTglEd.Year < 3000;
        if (!hasBatch || !hasExpiry)
        {
            throw new KmoBusinessException(
                "KMO_IMPLANT_TRACEABILITY_INCOMPLETE",
                $"Nomor batch dan tanggal kedaluwarsa fisik wajib diisi untuk {MaterialType} '{BrgId}'.",
                422,
                new { lineId = MaterialLineId, brgId = BrgId, materialType = MaterialType });
        }
    }

    public void MarkPosted(string targetStockLayer, string postingReference, string? stockBatchId = null)
    {
        if (IsBlood && !string.Equals(targetStockLayer, KmoTargetStockLayers.NonInventory, StringComparison.OrdinalIgnoreCase))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_BLOOD_LINE",
                "Baris realisasi darah tidak boleh diposting ke StockLedger inventory.",
                422,
                new { lineId = MaterialLineId, targetStockLayer });
        }

        if (IsPosted && !string.IsNullOrWhiteSpace(PostingReference))
        {
            throw new KmoBusinessException(
                "KMO_DUPLICATE_POST",
                $"Baris material '{MaterialLineId}' sudah diposting dengan referensi '{PostingReference}'.",
                409,
                new { lineId = MaterialLineId, postingReference = PostingReference });
        }

        TargetStockLayer = targetStockLayer;
        PostingReference = postingReference;
        if (!string.IsNullOrWhiteSpace(stockBatchId))
            StockBatchId = stockBatchId;
        IsPosted = true;
        LineVersion++;
    }

    public void MarkReversed(string reversalReference)
    {
        if (string.IsNullOrWhiteSpace(reversalReference))
            throw new ArgumentException("ReversalReference wajib diisi.", nameof(reversalReference));

        ReversalReference = reversalReference;
        IsPosted = false;
        LineVersion++;
    }
}

public sealed class OperationMaterialStagingModel
{
    public static readonly DateTime DefaultDate = new(3000, 1, 1);
    private readonly List<OperationMaterialLineModel> _lines;

    public OperationMaterialStagingModel(
        string materialId,
        string orderOpId,
        string regId,
        string prosedurId,
        string materialStatus = KmoMaterialStatusDb.NoMaterial,
        long materialVersion = 0,
        DateTime finalizedAt = default,
        string finalizedBy = "",
        DateTime pendingDueAt = default,
        string overrideReason = "",
        IEnumerable<OperationMaterialLineModel>? lines = null)
    {
        MaterialId = materialId;
        OrderOpId = orderOpId;
        RegId = regId ?? string.Empty;
        ProsedurId = prosedurId ?? string.Empty;
        MaterialStatus = string.IsNullOrWhiteSpace(materialStatus) ? KmoMaterialStatusDb.NoMaterial : materialStatus;
        MaterialVersion = materialVersion >= 0 ? materialVersion : 0;
        LoadedVersion = MaterialVersion;
        FinalizedAt = finalizedAt == default ? DefaultDate : finalizedAt;
        FinalizedBy = finalizedBy ?? string.Empty;
        PendingDueAt = pendingDueAt == default ? DefaultDate : pendingDueAt;
        OverrideReason = overrideReason ?? string.Empty;
        _lines = lines?.ToList() ?? [];
    }

    public string MaterialId { get; }
    public string OrderOpId { get; }
    public string RegId { get; }
    public string ProsedurId { get; }
    public string MaterialStatus { get; private set; }
    public long MaterialVersion { get; private set; }
    public long LoadedVersion { get; private set; }
    public DateTime FinalizedAt { get; private set; }
    public string FinalizedBy { get; private set; }
    public DateTime PendingDueAt { get; private set; }
    public string OverrideReason { get; private set; }
    public IReadOnlyList<OperationMaterialLineModel> Lines => _lines;
    public IReadOnlyList<OperationMaterialLineModel> ActiveLines => _lines.Where(x => !x.IsReversed).ToList();
    public IReadOnlyList<OperationMaterialLineModel> InventoryLines => ActiveLines.Where(x => !x.IsBlood).ToList();
    public IReadOnlyList<OperationMaterialLineModel> BloodLines => ActiveLines.Where(x => x.IsBlood).ToList();

    public void AssertExpectedVersion(long expectedVersion)
    {
        if (expectedVersion != MaterialVersion)
        {
            throw new KmoBusinessException(
                "KMO_CONCURRENCY_CONFLICT",
                $"Versi material tidak cocok. Versi saat ini {MaterialVersion}, diterima {expectedVersion}.",
                409,
                new { expectedVersion = MaterialVersion, actualVersion = expectedVersion });
        }
    }

    public void MarkPersisted() => LoadedVersion = MaterialVersion;

    public void StageMaterial(IEnumerable<OperationMaterialLineModel> newLines, long? expectedVersion = null)
    {
        if (expectedVersion.HasValue)
            AssertExpectedVersion(expectedVersion.Value);

        StageLines(newLines);
    }

    public void FinalizeMaterial(string actorId, DateTime finalizedAt, long? expectedVersion = null)
    {
        if (expectedVersion.HasValue)
            AssertExpectedVersion(expectedVersion.Value);

        if (string.IsNullOrWhiteSpace(actorId))
            throw new KmoBusinessException("KMO_INVALID_ACTOR", "ActorId wajib diisi.", 400);

        ValidateForFinalize();
        MarkFinalized(actorId, finalizedAt);
    }

    public void AmendMaterial(
        IEnumerable<OperationMaterialLineModel> newLines,
        string actorId,
        DateTime finalizedAt,
        string reason,
        long? expectedVersion = null)
    {
        if (expectedVersion.HasValue)
            AssertExpectedVersion(expectedVersion.Value);

        if (MaterialStatus is not (KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Amendment hanya dapat dilakukan pada material berstatus Finalized atau Amended. Status saat ini: '{MaterialStatus}'.",
                409);
        }

        if (string.IsNullOrWhiteSpace(actorId))
            throw new KmoBusinessException("KMO_INVALID_ACTOR", "ActorId wajib diisi.", 400);

        if (string.IsNullOrWhiteSpace(reason))
            throw new KmoBusinessException("KMO_INVALID_REASON", "Alasan amendment material wajib diisi.", 422);

        var lineList = newLines?.ToList() ?? [];
        if (lineList.Count == 0)
        {
            throw new KmoBusinessException(
                "KMO_MATERIAL_NOT_FINALIZED",
                "Amendment wajib menyertakan minimal satu baris material.",
                422);
        }

        foreach (var line in lineList)
        {
            line.ValidateForStaging();
            line.ValidateTraceability();
        }

        foreach (var activeLine in ActiveLines)
        {
            if (activeLine.IsPosted && !activeLine.IsReversed)
            {
                var revRef = string.IsNullOrWhiteSpace(activeLine.PostingReference)
                    ? $"REV:{activeLine.MaterialLineId}"
                    : $"REV:{activeLine.PostingReference}";
                activeLine.MarkReversed(revRef);
            }
        }

        ApplyAmendment(lineList, actorId, finalizedAt);
    }

    public void ReverseMaterial(string actorId, string reason, long? expectedVersion = null)
    {
        if (expectedVersion.HasValue)
            AssertExpectedVersion(expectedVersion.Value);

        if (string.IsNullOrWhiteSpace(actorId))
            throw new KmoBusinessException("KMO_INVALID_ACTOR", "ActorId wajib diisi.", 400);

        if (string.IsNullOrWhiteSpace(reason))
            throw new KmoBusinessException("KMO_INVALID_REASON", "Alasan reversal material wajib diisi.", 422);

        if (MaterialStatus is not (KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Reversal hanya dapat dilakukan pada material berstatus Finalized atau Amended. Status saat ini: '{MaterialStatus}'.",
                409);
        }

        foreach (var activeLine in ActiveLines)
        {
            if (activeLine.IsPosted && !activeLine.IsReversed)
            {
                var revRef = string.IsNullOrWhiteSpace(activeLine.PostingReference)
                    ? $"REV:{activeLine.MaterialLineId}"
                    : $"REV:{activeLine.PostingReference}";
                activeLine.MarkReversed(revRef);
            }
        }

        MarkReversed();
    }

    public static OperationMaterialStagingModel CreateNew(string orderOpId, string regId, string prosedurId) =>
        new(
            materialId: Ulid.NewUlid().ToString(),
            orderOpId: orderOpId,
            regId: regId,
            prosedurId: prosedurId,
            materialStatus: KmoMaterialStatusDb.NoMaterial,
            materialVersion: 0);

    public void StageLines(IEnumerable<OperationMaterialLineModel> newLines)
    {
        if (MaterialStatus is KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Material pada status '{MaterialStatus}' tidak dapat diubah langsung. Gunakan Amend atau Reversal.",
                409);
        }

        var lineList = newLines?.ToList() ?? [];
        foreach (var line in lineList)
            line.ValidateForStaging();

        var historicalReversed = _lines.Where(x => x.IsReversed).ToList();
        _lines.Clear();
        _lines.AddRange(historicalReversed);
        _lines.AddRange(lineList);

        if (MaterialStatus != KmoMaterialStatusDb.PendingMaterialFinalization)
            MaterialStatus = lineList.Count > 0 ? KmoMaterialStatusDb.Staged : KmoMaterialStatusDb.NoMaterial;

        MaterialVersion++;
    }

    public void ValidateForFinalize()
    {
        if (MaterialStatus is KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Material sudah berstatus '{MaterialStatus}'. Gunakan Amend untuk perubahan setelah finalisasi.",
                409);
        }

        var active = ActiveLines;
        if (active.Count == 0)
        {
            throw new KmoBusinessException(
                "KMO_MATERIAL_NOT_FINALIZED",
                "Belum ada baris material yang distaging untuk difinalisasi.",
                422);
        }

        foreach (var line in active)
        {
            line.ValidateForStaging();
            line.ValidateTraceability();
        }
    }

    public void ValidateTraceabilityForOverride()
    {
        foreach (var line in ActiveLines)
            line.ValidateTraceability();
    }

    public void MarkFinalized(string actorId, DateTime finalizedAt)
    {
        MaterialStatus = KmoMaterialStatusDb.Finalized;
        FinalizedAt = finalizedAt;
        FinalizedBy = actorId;
        MaterialVersion++;
    }

    public void MarkPendingMaterialFinalization(
        string actorId,
        DateTime overriddenAt,
        DateTime pendingDueAt,
        string reason)
    {
        if (MaterialStatus is KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Material sudah berstatus '{MaterialStatus}' dan tidak memerlukan emergency override.",
                409);
        }

        if (ActiveLines.Count == 0)
        {
            throw new KmoBusinessException(
                "KMO_MATERIAL_NOT_FINALIZED",
                "Daftar material staging wajib tersimpan sebelum Emergency Override.",
                422);
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10)
        {
            throw new KmoBusinessException(
                "KMO_INVALID_OVERRIDE_REASON",
                "Alasan emergency override minimal 10 karakter.",
                422);
        }

        ValidateTraceabilityForOverride();

        MaterialStatus = KmoMaterialStatusDb.PendingMaterialFinalization;
        FinalizedBy = actorId;
        PendingDueAt = pendingDueAt;
        OverrideReason = reason.Trim();
        MaterialVersion++;
    }

    public void MarkReversed()
    {
        if (MaterialStatus is not (KmoMaterialStatusDb.Finalized or KmoMaterialStatusDb.Amended))
        {
            throw new KmoBusinessException(
                "KMO_INVALID_STATE",
                $"Reversal hanya dapat dilakukan pada material berstatus Finalized atau Amended. Status saat ini: '{MaterialStatus}'.",
                409);
        }

        MaterialStatus = KmoMaterialStatusDb.Staged;
        MaterialVersion++;
    }

    public void ApplyAmendment(IEnumerable<OperationMaterialLineModel> newPostedLines, string actorId, DateTime finalizedAt)
    {
        var activeNew = newPostedLines?.ToList() ?? [];
        if (activeNew.Count == 0)
        {
            throw new KmoBusinessException(
                "KMO_MATERIAL_NOT_FINALIZED",
                "Amendment wajib menyertakan minimal satu baris material.",
                422);
        }

        var preservedReversed = _lines.Where(x => x.IsReversed).ToList();
        _lines.Clear();
        _lines.AddRange(preservedReversed);
        _lines.AddRange(activeNew);

        MaterialStatus = KmoMaterialStatusDb.Amended;
        FinalizedAt = finalizedAt;
        FinalizedBy = actorId;
        MaterialVersion++;
    }
}
