using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabMasterFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public record LabSpecimenMasterUpdateCmd(
    string SpecimenId,
    string SpecimenCode,
    string SpecimenName,
    string? SnomedCode,
    bool IsActive,
    string UserId) : IRequest<LabSpecimenMasterResponse>, ILabSpecimenKey;

public class LabSpecimenMasterUpdateHandler
    : IRequestHandler<LabSpecimenMasterUpdateCmd, LabSpecimenMasterResponse>
{
    private readonly ILabSpecimenMasterRepo _repo;
    private readonly ITglJamProvider _clock;

    public LabSpecimenMasterUpdateHandler(
        ILabSpecimenMasterRepo repo,
        ITglJamProvider clock)
    {
        _repo = repo;
        _clock = clock;
    }

    public Task<LabSpecimenMasterResponse> Handle(
        LabSpecimenMasterUpdateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.SpecimenId, nameof(request.SpecimenId));
        Guard.Against.NullOrWhiteSpace(request.SpecimenCode, nameof(request.SpecimenCode));
        Guard.Against.NullOrWhiteSpace(request.SpecimenName, nameof(request.SpecimenName));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var existing = _repo.LoadEntity(request)
            .GetValueOrThrow($"LabSpecimenMaster '{request.SpecimenId}' not found");

        var updated = existing.Update(
            request.SpecimenCode,
            request.SpecimenName,
            request.SnomedCode,
            request.IsActive,
            request.UserId,
            _clock.Now);

        _repo.SaveChanges(updated);

        return Task.FromResult(new LabSpecimenMasterResponse(
            updated.SpecimenId,
            updated.SpecimenCode,
            updated.SpecimenName,
            updated.SnomedCode,
            updated.IsActive));
    }
}
