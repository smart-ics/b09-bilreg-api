using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabMasterFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public record LabSpecimenMasterResponse(
    string SpecimenId,
    string SpecimenCode,
    string SpecimenName,
    string SnomedCode,
    bool IsActive);

public record LabSpecimenMasterCreateCmd(
    string SpecimenId,
    string SpecimenCode,
    string SpecimenName,
    string? SnomedCode,
    bool IsActive,
    string UserId) : IRequest<LabSpecimenMasterResponse>, ILabSpecimenKey;

public class LabSpecimenMasterCreateHandler
    : IRequestHandler<LabSpecimenMasterCreateCmd, LabSpecimenMasterResponse>
{
    private readonly ILabSpecimenMasterRepo _repo;
    private readonly ITglJamProvider _clock;

    public LabSpecimenMasterCreateHandler(
        ILabSpecimenMasterRepo repo,
        ITglJamProvider clock)
    {
        _repo = repo;
        _clock = clock;
    }

    public Task<LabSpecimenMasterResponse> Handle(
        LabSpecimenMasterCreateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.SpecimenId, nameof(request.SpecimenId));
        Guard.Against.NullOrWhiteSpace(request.SpecimenCode, nameof(request.SpecimenCode));
        Guard.Against.NullOrWhiteSpace(request.SpecimenName, nameof(request.SpecimenName));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var existing = _repo.LoadEntity(request);
        if (existing.HasValue)
            throw new InvalidOperationException($"LabSpecimenMaster '{request.SpecimenId}' already exists");

        var model = LabSpecimenMasterModel.Create(
            request.SpecimenId,
            request.SpecimenCode,
            request.SpecimenName,
            request.SnomedCode,
            request.IsActive,
            request.UserId,
            _clock.Now);

        _repo.SaveChanges(model);

        return Task.FromResult(new LabSpecimenMasterResponse(
            model.SpecimenId,
            model.SpecimenCode,
            model.SpecimenName,
            model.SnomedCode,
            model.IsActive));
    }
}
