using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.DiagnosisSnomedFeature;

public record AddSnomedProcedureCommand(
    string RegId,
    string ProcedureCategoryId,
    string BodySiteId,
    string UserrId)
    : IRequest<BrmGatewayResult<JsonElement?>>;

public record RemoveSnomedProcedureCommand(
    string RegId,
    string? ProcedureCategoryId,
    string BodySiteId,
    int? NoUrut)
    : IRequest<BrmGatewayResult<string>>;

public record SnomedProcedureSetUrutCommand(
    string RegId,
    string? ProcedureCategoryId,
    string BodySiteId,
    int NoUrut)
    : IRequest<BrmGatewayResult<string>>;

public class DiagnosisSnomedCommandHandlers(IDiagnosisSnomedEmrGateway gateway)
    : IRequestHandler<AddSnomedProcedureCommand, BrmGatewayResult<JsonElement?>>,
      IRequestHandler<RemoveSnomedProcedureCommand, BrmGatewayResult<string>>,
      IRequestHandler<SnomedProcedureSetUrutCommand, BrmGatewayResult<string>>
{
    public Task<BrmGatewayResult<JsonElement?>> Handle(
        AddSnomedProcedureCommand request,
        CancellationToken ct)
        => gateway.Add(
            new AddSnomedProcedureRequest(request.RegId, request.ProcedureCategoryId, request.BodySiteId, request.UserrId),
            ct);

    public Task<BrmGatewayResult<string>> Handle(
        RemoveSnomedProcedureCommand request,
        CancellationToken ct)
        => gateway.Remove(
            new RemoveSnomedProcedureRequest(request.RegId, request.ProcedureCategoryId, request.BodySiteId, request.NoUrut),
            ct);

    public Task<BrmGatewayResult<string>> Handle(
        SnomedProcedureSetUrutCommand request,
        CancellationToken ct)
        => gateway.SetUrut(
            new SnomedProcedureSetUrutRequest(request.RegId, request.ProcedureCategoryId, request.BodySiteId, request.NoUrut),
            ct);
}
