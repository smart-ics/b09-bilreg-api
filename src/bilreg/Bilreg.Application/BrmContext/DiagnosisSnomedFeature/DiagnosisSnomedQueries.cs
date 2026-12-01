using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.DiagnosisSnomedFeature;

public record ListSnomedProcedureQuery(string RegId)
    : IRequest<BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>>;

public class ListSnomedProcedureQueryHandler(IDiagnosisSnomedEmrGateway gateway)
    : IRequestHandler<ListSnomedProcedureQuery, BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>>
{
    public Task<BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>> Handle(
        ListSnomedProcedureQuery request,
        CancellationToken ct)
        => gateway.ListByRegId(request.RegId, ct);
}
