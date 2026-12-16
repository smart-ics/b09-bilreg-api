using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabMasterFeature;
using MediatR;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public record LabSpecimenMasterGetQuery(string SpecimenId)
    : IRequest<LabSpecimenMasterResponse>, ILabSpecimenKey;

public class LabSpecimenMasterGetHandler
    : IRequestHandler<LabSpecimenMasterGetQuery, LabSpecimenMasterResponse>
{
    private readonly ILabSpecimenMasterRepo _repo;

    public LabSpecimenMasterGetHandler(ILabSpecimenMasterRepo repo)
    {
        _repo = repo;
    }

    public Task<LabSpecimenMasterResponse> Handle(
        LabSpecimenMasterGetQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.SpecimenId, nameof(request.SpecimenId));

        var model = _repo.LoadEntity(request)
            .GetValueOrThrow($"LabSpecimenMaster '{request.SpecimenId}' not found");

        return Task.FromResult(new LabSpecimenMasterResponse(
            model.SpecimenId,
            model.SpecimenCode,
            model.SpecimenName,
            model.SnomedCode,
            model.IsActive));
    }
}
