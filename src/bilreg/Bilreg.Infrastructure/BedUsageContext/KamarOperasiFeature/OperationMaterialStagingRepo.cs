using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public sealed class OperationMaterialStagingRepo : IOperationMaterialStagingRepo
{
    private readonly IOperationMaterialStagingDal _dal;

    public OperationMaterialStagingRepo(IOperationMaterialStagingDal dal)
    {
        _dal = dal;
    }

    public MayBe<OperationMaterialStagingModel> LoadByOrderOpId(string orderOpId)
    {
        if (string.IsNullOrWhiteSpace(orderOpId))
            return MayBe<OperationMaterialStagingModel>.None;

        var header = _dal.GetHeaderByOrderOpId(orderOpId);
        if (header is null)
            return MayBe<OperationMaterialStagingModel>.None;

        var lineDtos = _dal.ListLines(header.MaterialId);
        var lines = lineDtos.Select(MapToDomain).ToList();

        var model = new OperationMaterialStagingModel(
            materialId: header.MaterialId,
            orderOpId: header.OrderOpId,
            regId: header.RegId,
            prosedurId: header.ProsedurId,
            materialStatus: header.MaterialStatus,
            materialVersion: header.MaterialVersion,
            finalizedAt: header.FinalizedAt,
            finalizedBy: header.FinalizedBy,
            pendingDueAt: header.PendingDueAt,
            overrideReason: header.OverrideReason,
            lines: lines);

        return MayBe.From(model);
    }

    public void SaveChanges(OperationMaterialStagingModel model)
    {
        var headerDto = new OperationMaterialStagingDto(
            MaterialId: model.MaterialId,
            OrderOpId: model.OrderOpId,
            RegId: model.RegId,
            ProsedurId: model.ProsedurId,
            MaterialStatus: model.MaterialStatus,
            MaterialVersion: model.MaterialVersion,
            FinalizedAt: model.FinalizedAt,
            FinalizedBy: model.FinalizedBy,
            PendingDueAt: model.PendingDueAt,
            OverrideReason: model.OverrideReason);

        var lineDtos = model.Lines.Select(MapToDto).ToList();
        _dal.Save(headerDto, lineDtos, model.LoadedVersion);
        model.MarkPersisted();
    }

    private static OperationMaterialLineModel MapToDomain(OperationMaterialLineDto dto)
    {
        var isBlood = string.Equals(dto.LineType, KmoMaterialLineTypes.Blood, StringComparison.OrdinalIgnoreCase)
            || string.Equals(dto.MaterialType, KmoMaterialTypes.Blood, StringComparison.OrdinalIgnoreCase);
        var normalizedMaterialType = KmoMaterialTypes.Normalize(dto.MaterialType);
        var materialType = KmoMaterialTypes.IsValid(normalizedMaterialType)
            ? normalizedMaterialType
            : (isBlood ? KmoMaterialTypes.Blood : KmoMaterialTypes.Bmhp);
        var bloodComponent = isBlood ? dto.StockBatchId : string.Empty;
        var bloodBagNumber = isBlood ? dto.PhysicalNoBatch : string.Empty;

        return new OperationMaterialLineModel(
            materialLineId: dto.MaterialLineId,
            materialId: dto.MaterialId,
            lineType: dto.LineType,
            materialType: materialType,
            brgId: dto.BrgId,
            quantity: dto.Quantity,
            costClassification: dto.CostClassification,
            sourceServiceId: dto.SourceServiceId,
            physicalNoBatch: isBlood ? string.Empty : dto.PhysicalNoBatch,
            physicalTglEd: dto.PhysicalTglEd,
            stockBatchId: isBlood ? string.Empty : dto.StockBatchId,
            targetStockLayer: dto.TargetStockLayer,
            postingReference: dto.PostingReference,
            reversalReference: dto.ReversalReference,
            lineVersion: dto.LineVersion,
            isPosted: dto.IsPosted,
            bloodComponent: bloodComponent,
            bloodBagNumber: bloodBagNumber);
    }

    private static OperationMaterialLineDto MapToDto(OperationMaterialLineModel line)
    {
        return new OperationMaterialLineDto(
            MaterialLineId: line.MaterialLineId,
            MaterialId: line.MaterialId,
            LineType: line.LineType,
            MaterialType: KmoMaterialTypes.Normalize(line.MaterialType),
            BrgId: line.BrgId,
            Quantity: line.Quantity,
            CostClassification: line.CostClassification,
            SourceServiceId: line.SourceServiceId,
            PhysicalNoBatch: line.IsBlood ? line.BloodBagNumber : line.PhysicalNoBatch,
            PhysicalTglEd: line.PhysicalTglEd,
            StockBatchId: line.IsBlood ? line.BloodComponent : line.StockBatchId,
            TargetStockLayer: line.TargetStockLayer,
            PostingReference: line.PostingReference,
            ReversalReference: line.ReversalReference,
            LineVersion: line.LineVersion,
            IsPosted: line.IsPosted);
    }
}
