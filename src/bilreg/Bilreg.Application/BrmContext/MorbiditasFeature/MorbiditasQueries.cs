using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.MorbiditasFeature;

public record GetMorbiditasByRegIdQuery(string RegId)
    : IRequest<BrmGatewayResult<BrmMorbiditasGetDto>>;

public record ListMorbiditasPasienQuery(string TglYmd, string? LayananId = null, string? DokterId = null)
    : IRequest<BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>>;

public record ListMorbiditasByPeriodeQuery(string Tgl1, string Tgl2)
    : IRequest<BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>>;

public class MorbiditasQueryHandlers(IMorbiditasEmrGateway gateway)
    : IRequestHandler<GetMorbiditasByRegIdQuery, BrmGatewayResult<BrmMorbiditasGetDto>>,
      IRequestHandler<ListMorbiditasPasienQuery, BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>>,
      IRequestHandler<ListMorbiditasByPeriodeQuery, BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>>
{
    public Task<BrmGatewayResult<BrmMorbiditasGetDto>> Handle(
        GetMorbiditasByRegIdQuery request,
        CancellationToken ct)
        => gateway.GetByRegId(request.RegId, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>> Handle(
        ListMorbiditasPasienQuery request,
        CancellationToken ct)
        => gateway.ListPasien(request.TglYmd, request.LayananId, request.DokterId, ct);

    public Task<BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>> Handle(
        ListMorbiditasByPeriodeQuery request,
        CancellationToken ct)
        => gateway.ListByPeriode(request.Tgl1, request.Tgl2, ct);
}
