using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.Diagnosis9CmFeature;

public record ListDiagnosis9CmQuery(string RegId)
    : IRequest<BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>>;

public class ListDiagnosis9CmQueryHandler(IDiagnosis9CmEmrGateway gateway)
    : IRequestHandler<ListDiagnosis9CmQuery, BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>>
{
    public Task<BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>> Handle(
        ListDiagnosis9CmQuery request,
        CancellationToken ct)
        => gateway.ListByRegId(request.RegId, ct);
}
