using MediatR;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public record LabSpecimenMasterListQuery(string? Search = null, bool? IsActive = null)
    : IRequest<IEnumerable<LabSpecimenMasterResponse>>;

public class LabSpecimenMasterListHandler
    : IRequestHandler<LabSpecimenMasterListQuery, IEnumerable<LabSpecimenMasterResponse>>
{
    private readonly ILabSpecimenMasterRepo _repo;

    public LabSpecimenMasterListHandler(ILabSpecimenMasterRepo repo)
    {
        _repo = repo;
    }

    public Task<IEnumerable<LabSpecimenMasterResponse>> Handle(
        LabSpecimenMasterListQuery request,
        CancellationToken cancellationToken)
    {
        var specimens = string.IsNullOrWhiteSpace(request.Search) && request.IsActive is null
            ? _repo.ListData()
            : _repo.ListData(request.Search, request.IsActive);

        var response = specimens.Select(x => new LabSpecimenMasterResponse(
            x.SpecimenId,
            x.SpecimenCode,
            x.SpecimenName,
            x.SnomedCode,
            x.IsActive));

        return Task.FromResult(response);
    }
}
