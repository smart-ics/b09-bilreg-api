using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.MorbiditasFeature;

public record GetMorbiditasByRegIdQuery(string RegId)
    : IRequest<BrmGatewayResult<BrmMorbiditasGetDto>>;

public record ListMorbiditasPasienQuery(string TglYmd, string? LayananId = null, string? DokterId = null)
    : IRequest<BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>>;

public record ListMorbiditasByPeriodeQuery(string Tgl1, string Tgl2)
    : IRequest<BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>>;

public record GetDoctorDiagnosisQuery(string RegId)
    : IRequest<BrmGatewayResult<JsonElement?>>;

public record GetChartQuery(string ChartId)
    : IRequest<BrmGatewayResult<JsonElement?>>;

public class MorbiditasQueryHandlers(IMorbiditasEmrGateway gateway)
    : IRequestHandler<GetMorbiditasByRegIdQuery, BrmGatewayResult<BrmMorbiditasGetDto>>,
      IRequestHandler<ListMorbiditasPasienQuery, BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>>,
      IRequestHandler<ListMorbiditasByPeriodeQuery, BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>>,
      IRequestHandler<GetDoctorDiagnosisQuery, BrmGatewayResult<JsonElement?>>,
      IRequestHandler<GetChartQuery, BrmGatewayResult<JsonElement?>>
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

    public Task<BrmGatewayResult<JsonElement?>> Handle(
        GetDoctorDiagnosisQuery request,
        CancellationToken ct)
        => gateway.GetDoctorDiagnosis(request.RegId, ct);

    public Task<BrmGatewayResult<JsonElement?>> Handle(
        GetChartQuery request,
        CancellationToken ct)
        => gateway.GetChart(request.ChartId, ct);
}
