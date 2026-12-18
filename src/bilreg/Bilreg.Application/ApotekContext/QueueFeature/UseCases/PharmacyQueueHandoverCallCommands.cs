using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

public record PharmacyQueueCallSerahWorkstationCmd(
    string WorkstationId,
    string? AntrianId = null,
    int? NoUrut = null,
    byte[]? ExpectedRowVersion = null,
    string UserId = "") : IRequest<PharmacyWorkstationCallMutationResponse>;

public class PharmacyQueueHandoverCallCommandsHandler :
    IRequestHandler<PharmacyQueueCallSerahWorkstationCmd, PharmacyWorkstationCallMutationResponse>
{
    private readonly IPharmacyQueueOperationRepo _opRepo;
    private readonly IApotekQueueEntryRepo _queueRepo;
    private readonly IPharmacyQueuePublisher _publisher;
    private readonly ITglJamProvider _clock;
    private readonly IAptAuthorizationPolicy _auth;

    public PharmacyQueueHandoverCallCommandsHandler(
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
        PharmacyQueueCallSerahWorkstationCmd request,
        CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PharmacyQueueCallSerahWorkstationCmd), request.UserId);
        var now = _clock.Now;
        var res = _opRepo.CallSerahWorkstation(
            request.WorkstationId,
            request.AntrianId,
            request.NoUrut,
            request.ExpectedRowVersion ?? Array.Empty<byte>(),
            request.UserId,
            now);

        var helper = new PharmacyQueueIntakeCallCommandsHandler(_opRepo, _queueRepo, _publisher, _clock, _auth);
        return await helper.BuildAndPublishAsync(
            request.WorkstationId,
            res,
            now,
            "Nomor antrean serah obat dipanggil.",
            cancellationToken);
    }
}
