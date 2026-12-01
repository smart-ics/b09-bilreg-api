using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.RencanaKontrolFeature;

public record ListRencanaKontrolQuery(string PasienId)
    : IRequest<BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>>;

public class ListRencanaKontrolQueryHandler(IRencanaKontrolEmrGateway gateway)
    : IRequestHandler<ListRencanaKontrolQuery, BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>>
{
    public Task<BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>> Handle(
        ListRencanaKontrolQuery request,
        CancellationToken ct)
        => gateway.ListByPasienId(request.PasienId, ct);
}
