using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using MediatR;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultStageSatuSehatCmd(string OrderId) : IRequest<LabResultStageSatuSehatResponse>;

public record LabResultStageSatuSehatResponse(
    string OrderId,
    string ResultDocumentId,
    string SatuSehatStagingStatus,
    string Message);

public class LabResultStageSatuSehatHandler : IRequestHandler<LabResultStageSatuSehatCmd, LabResultStageSatuSehatResponse>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;
    private readonly ISasetResultLabOutboundService _sasetOutboundService;

    public LabResultStageSatuSehatHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ISasetResultLabOutboundService sasetOutboundService)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
        _sasetOutboundService = sasetOutboundService;
    }

    public async Task<LabResultStageSatuSehatResponse> Handle(
        LabResultStageSatuSehatCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));

        var order = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        var result = _labResultDocumentRepo.LoadByOrderId(request.OrderId)
            .GetValueOrThrow($"LabResultDocument untuk order '{request.OrderId}' tidak ditemukan.");

        if (result.ResultStatus != LabResultStatusEnum.Verified &&
            result.ResultStatus != LabResultStatusEnum.Released)
        {
            throw new InvalidOperationException(
                $"LabResultDocument '{result.ResultDocumentId}' berstatus {result.ResultStatus}; staging SatuSehat hanya diperbolehkan setelah hasil diverifikasi.");
        }

        if (result.SatuSehatStagingStatus == LabResultDocumentModel.StagingStaged)
        {
            return new LabResultStageSatuSehatResponse(
                order.OrderId,
                result.ResultDocumentId,
                LabResultDocumentModel.StagingStaged,
                "Dokumen hasil lab sudah berstatus Staged.");
        }

        if (!result.IsTerminologyComplete())
        {
            result.MarkSatuSehatPendingMapping();
            _labResultDocumentRepo.SaveChanges(result);
            return new LabResultStageSatuSehatResponse(
                order.OrderId,
                result.ResultDocumentId,
                LabResultDocumentModel.StagingPendingMapping,
                "Mapping terminologi LOINC/SNOMED-CT belum lengkap.");
        }

        var icsId = !string.IsNullOrWhiteSpace(order.BillingTindakanId)
            ? order.BillingTindakanId
            : order.OrderId;

        var stageResult = await TryStageAsync(icsId, cancellationToken);
        if (stageResult.IsSuccess)
        {
            result.MarkSatuSehatStaged();
            _labResultDocumentRepo.SaveChanges(result);
            return new LabResultStageSatuSehatResponse(
                order.OrderId,
                result.ResultDocumentId,
                LabResultDocumentModel.StagingStaged,
                "Staging SatuSehat berhasil.");
        }

        result.MarkSatuSehatStagingFailed();
        _labResultDocumentRepo.SaveChanges(result);
        return new LabResultStageSatuSehatResponse(
            order.OrderId,
            result.ResultDocumentId,
            LabResultDocumentModel.StagingFailed,
            stageResult.ErrorMessage ?? "Staging SatuSehat gagal.");
    }

    private async Task<SasetStageResult> TryStageAsync(string icsId, CancellationToken cancellationToken)
    {
        try
        {
            return await _sasetOutboundService.StageLabResultAsync(icsId, cancellationToken);
        }
        catch (Exception ex)
        {
            return new SasetStageResult(false, ex.Message);
        }
    }

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
