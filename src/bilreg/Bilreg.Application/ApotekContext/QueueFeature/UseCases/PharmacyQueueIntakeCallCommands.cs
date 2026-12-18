using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

public record PharmacyQueueCallNextCmd(
    string WorkstationId,
    string? AntrianId = null,
    int? NoUrut = null,
    byte[]? ExpectedRowVersion = null,
    string UserId = "") : IRequest<PharmacyWorkstationCallMutationResponse>;

public record PharmacyQueueRecallWorkstationCmd(
    string WorkstationId,
    byte[] RowVersion,
    string UserId = "") : IRequest<PharmacyWorkstationCallMutationResponse>;

public record PharmacyQueueStartServiceWorkstationCmd(
    string WorkstationId,
    byte[] RowVersion,
    string UserId = "") : IRequest<PharmacyWorkstationCallMutationResponse>;

public record PharmacyQueueReleaseWorkstationCmd(
    string WorkstationId,
    byte[] RowVersion,
    string UserId = "") : IRequest<PharmacyWorkstationCallMutationResponse>;

public record PharmacyQueueSkipWorkstationCmd(
    string WorkstationId,
    string Reason,
    byte[] RowVersion,
    string UserId = "") : IRequest<PharmacyWorkstationCallMutationResponse>;

public class PharmacyQueueIntakeCallCommandsHandler :
    IRequestHandler<PharmacyQueueCallNextCmd, PharmacyWorkstationCallMutationResponse>,
    IRequestHandler<PharmacyQueueRecallWorkstationCmd, PharmacyWorkstationCallMutationResponse>,
    IRequestHandler<PharmacyQueueStartServiceWorkstationCmd, PharmacyWorkstationCallMutationResponse>,
    IRequestHandler<PharmacyQueueReleaseWorkstationCmd, PharmacyWorkstationCallMutationResponse>,
    IRequestHandler<PharmacyQueueSkipWorkstationCmd, PharmacyWorkstationCallMutationResponse>
{
    private readonly IPharmacyQueueOperationRepo _opRepo;
    private readonly IApotekQueueEntryRepo _queueRepo;
    private readonly IPharmacyQueuePublisher _publisher;
    private readonly ITglJamProvider _clock;
    private readonly IAptAuthorizationPolicy _auth;

    public PharmacyQueueIntakeCallCommandsHandler(
        IPharmacyQueueOperationRepo opRepo,
        IApotekQueueEntryRepo queueRepo,
        IPharmacyQueuePublisher publisher,
        ITglJamProvider clock,
        IAptAuthorizationPolicy auth)
    {
        _opRepo = opRepo;
        _queueRepo = queueRepo;
        _publisher = publisher;
        _clock = clock;
        _auth = auth;
    }

    public async Task<PharmacyWorkstationCallMutationResponse> Handle(
        PharmacyQueueCallNextCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueCallNextCmd), request.UserId);
        var now = _clock.Now;
        var res = _opRepo.CallNextWorkstation(
            request.WorkstationId,
            request.AntrianId,
            request.NoUrut,
            request.ExpectedRowVersion ?? Array.Empty<byte>(),
            request.UserId,
            now);

        return await BuildAndPublishAsync(request.WorkstationId, res, now, "Nomor antrean dipanggil.", cancellationToken);
    }

    public async Task<PharmacyWorkstationCallMutationResponse> Handle(
        PharmacyQueueRecallWorkstationCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueRecallWorkstationCmd), request.UserId);
        var now = _clock.Now;
        var res = _opRepo.RecallWorkstation(request.WorkstationId, request.RowVersion, request.UserId, now);

        return await BuildAndPublishAsync(request.WorkstationId, res, now, "Nomor antrean dipanggil ulang.", cancellationToken);
    }

    public async Task<PharmacyWorkstationCallMutationResponse> Handle(
        PharmacyQueueStartServiceWorkstationCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueStartServiceWorkstationCmd), request.UserId);
        var now = _clock.Now;
        var res = _opRepo.StartServiceWorkstation(request.WorkstationId, request.RowVersion, request.UserId, now);

        return await BuildAndPublishAsync(request.WorkstationId, res, now, "Pelayanan dimulai.", cancellationToken);
    }

    public async Task<PharmacyWorkstationCallMutationResponse> Handle(
        PharmacyQueueReleaseWorkstationCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueReleaseWorkstationCmd), request.UserId);
        var now = _clock.Now;
        var res = _opRepo.ReleaseWorkstation(request.WorkstationId, request.RowVersion, request.UserId, now);

        return await BuildAndPublishAsync(request.WorkstationId, res, now, "Klaim workstation dilepas.", cancellationToken);
    }

    public async Task<PharmacyWorkstationCallMutationResponse> Handle(
        PharmacyQueueSkipWorkstationCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueSkipWorkstationCmd), request.UserId);
        var now = _clock.Now;
        var res = _opRepo.SkipWorkstation(request.WorkstationId, request.Reason, request.RowVersion, request.UserId, now);

        return await BuildAndPublishAsync(request.WorkstationId, res, now, "Nomor antrean dilewati.", cancellationToken);
    }

    internal async Task<PharmacyWorkstationCallMutationResponse> BuildAndPublishAsync(
        string workstationId,
        WorkstationCallMutationResult res,
        DateTime now,
        string successMessage,
        CancellationToken cancellationToken)
    {
        var callOpt = _opRepo.GetWorkstationCall(workstationId);
        var ws = callOpt.HasValue ? callOpt.Value.Workstation : null;
        var call = callOpt.HasValue ? callOpt.Value.Call : null;

        if (!res.Success)
        {
            return new PharmacyWorkstationCallMutationResponse(
                workstationId,
                ws?.DisplayName ?? string.Empty,
                ws?.LayananId ?? string.Empty,
                res.AntrianId,
                res.NoUrut,
                string.Empty,
                res.CalledServicePointId,
                call?.ClaimState ?? WorkstationClaimStateEnum.Idle,
                call?.IsActive ?? false,
                res.AnnouncementVersion,
                now,
                res.RowVersion,
                false,
                res.FailureReason);
        }

        var queueLabel = string.Empty;
        if (!string.IsNullOrWhiteSpace(res.AntrianId) && res.NoUrut > 0)
        {
            var entry = _queueRepo.LoadEntity(ApotekQueueEntryModel.Key(res.AntrianId, res.NoUrut));
            if (entry.HasValue)
                queueLabel = entry.Value.QueueLabel;
        }

        var layananId = ws?.LayananId ?? string.Empty;
        await _publisher.PublishWorklistRefresh(layananId, cancellationToken);
        await _publisher.PublishDisplayRefresh(workstationId, layananId, res.CalledServicePointId, res.AnnouncementVersion, cancellationToken);

        return new PharmacyWorkstationCallMutationResponse(
            workstationId,
            ws?.DisplayName ?? string.Empty,
            layananId,
            res.AntrianId,
            res.NoUrut,
            queueLabel,
            res.CalledServicePointId,
            call?.ClaimState ?? WorkstationClaimStateEnum.Idle,
            call?.IsActive ?? false,
            res.AnnouncementVersion,
            now,
            res.RowVersion,
            true,
            successMessage);
    }
}
