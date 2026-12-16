using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.Shared;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultVerifyCmd(
    string OrderId,
    string VerifiedUserId,
    DateTime VerifiedDate,
    string ExpertiseNote = "")
    : IRequest;

public class LabResultVerifyHandler : IRequestHandler<LabResultVerifyCmd>
{
    public const string EmrLabelSourceContext = "Lab.HasilLab";
    private static readonly DateTime EmptyDateSentinel = new(3000, 1, 1);

    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;
    private readonly ICurrentUserContext _currentUser;
    private readonly IEmrLabelOutboundEnqueueService? _emrLabelEnqueueService;
    private readonly ILabEmrLabelPayloadBuilder? _emrLabelPayloadBuilder;
    private readonly ISasetResultLabOutboundService? _sasetOutboundService;

    public LabResultVerifyHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ICurrentUserContext currentUser,
        IEmrLabelOutboundEnqueueService? emrLabelEnqueueService,
        ILabEmrLabelPayloadBuilder? emrLabelPayloadBuilder,
        ISasetResultLabOutboundService? sasetOutboundService = null)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
        _currentUser = currentUser;
        _emrLabelEnqueueService = emrLabelEnqueueService;
        _emrLabelPayloadBuilder = emrLabelPayloadBuilder;
        _sasetOutboundService = sasetOutboundService;
    }

    public LabResultVerifyHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ICurrentUserContext currentUser)
        : this(labOrderRepo, labResultDocumentRepo, currentUser, null, null, null)
    {
    }

    public LabResultVerifyHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo)
        : this(labOrderRepo, labResultDocumentRepo, null!, null, null, null)
    {
    }

    public async Task Handle(LabResultVerifyCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.VerifiedUserId, nameof(request.VerifiedUserId));

        if (request.VerifiedDate == default || request.VerifiedDate.Date == EmptyDateSentinel.Date)
            throw new ArgumentException("VerifiedDate wajib diisi dengan tanggal valid.", nameof(request.VerifiedDate));

        var verifiedAt = request.VerifiedDate.Kind == DateTimeKind.Utc
            ? request.VerifiedDate.ToLocalTime()
            : request.VerifiedDate;

        EnsureVerifierAuthorization();

        var order = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        if (order.LabOrderStatus != LabOrderStatusEnum.Recorded)
            throw new InvalidOperationException(
                $"LabOrder '{request.OrderId}' berstatus {order.LabOrderStatus}; verifikasi hanya diperbolehkan saat status Recorded.");

        var result = _labResultDocumentRepo.LoadByOrderId(request.OrderId)
            .GetValueOrThrow($"LabResultDocument untuk order '{request.OrderId}' tidak ditemukan.");

        if (result.ResultStatus == LabResultStatusEnum.Verified)
            throw new InvalidOperationException(
                $"Hasil untuk order '{request.OrderId}' sudah diverifikasi.");

        var actorUserId = _currentUser?.GetActorUserId();
        var auditUserId = string.IsNullOrWhiteSpace(actorUserId) || actorUserId == "SYSTEM"
            ? request.VerifiedUserId
            : actorUserId;

        result.Verify(request.VerifiedUserId, verifiedAt, request.ExpertiseNote, auditUserId);
        order.MarkVerified(auditUserId, verifiedAt);

        if (result.IsTerminologyComplete())
        {
            if (_sasetOutboundService is not null)
            {
                var icsId = !string.IsNullOrWhiteSpace(order.BillingTindakanId)
                    ? order.BillingTindakanId
                    : order.OrderId;

                var stageResult = await TryStageSatuSehatAsync(icsId, cancellationToken);
                if (stageResult.IsSuccess)
                    result.MarkSatuSehatStaged();
                else
                    result.MarkSatuSehatStagingFailed();
            }
        }
        else
        {
            result.MarkSatuSehatPendingMapping();
        }

        using var trans = TransHelper.NewScope();
        _labOrderRepo.SaveChanges(order);
        _labResultDocumentRepo.SaveChanges(result);
        EnqueueEmrLabelIfEligible(order, result);
        trans.Complete();
    }

    private async Task<SasetStageResult> TryStageSatuSehatAsync(string icsId, CancellationToken cancellationToken)
    {
        try
        {
            return await _sasetOutboundService!.StageLabResultAsync(icsId, cancellationToken);
        }
        catch (Exception ex)
        {
            return new SasetStageResult(false, ex.Message);
        }
    }

    private void EnqueueEmrLabelIfEligible(LabOrderModel order, LabResultDocumentModel result)
    {
        if (_emrLabelEnqueueService is null || _emrLabelPayloadBuilder is null)
            return;

        if (!IsEligibleForEmrLabel(order, result))
            return;

        var payload = _emrLabelPayloadBuilder.Build(order, result);
        var payloadJson = _emrLabelPayloadBuilder.Serialize(payload);
        _emrLabelEnqueueService.EnqueueOrUpdate(
            regId: payload.RegId,
            reffId: payload.ReffId,
            labelTypeId: payload.LabelTypeId,
            sourceContext: EmrLabelSourceContext,
            payloadJson: payloadJson,
            targetEndpoint: EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            createdAt: result.VerifiedDate);
    }

    private static bool IsEligibleForEmrLabel(LabOrderModel order, LabResultDocumentModel result)
        => result.ResultSource != LabResultSourceEnum.ExternalLis
           && order.OrderSource != LabOrderSourceEnum.ExternalPatient
           && !string.IsNullOrWhiteSpace(order.BillingTindakanId);

    private void EnsureVerifierAuthorization()
    {
        var roles = _currentUser?.GetRoles();
        if (roles is null || !roles.Any(IsAuthorizedRoleOrPermission))
        {
            throw new UnauthorizedAccessException(
                "Verifikasi hasil laboratorium hanya dapat dilakukan oleh Dokter Spesialis Patologi Klinik (doktersppk), LAB-SPV, administrator, atau pemilik izin 'lab.result.verify'.");
        }
    }

    private static bool IsAuthorizedRoleOrPermission(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
            return false;

        var normalized = role.Trim();
        return normalized.Equals("doktersppk", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("dokter_sppk", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("sp.pk", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("sppk", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("LAB-SPV", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("LabSupervisor", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("admin", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("administrator", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("lab.result.verify", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("celestial", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
