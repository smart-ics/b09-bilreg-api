using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.Diagnosis9CmFeature;

public record AddDiagnosis9CmCommand(string RegId, string Icd9CmId, string UserrId)
    : IRequest<BrmGatewayResult<BrmAddDiagnosis9CmResultDto>>;

public record RemoveDiagnosis9CmCommand(string RegId, string Icd9CmId)
    : IRequest<BrmGatewayResult<string>>;

public record DeleteRegDiagnosis9CmCommand(string RegId)
    : IRequest<BrmGatewayResult<string>>;

public record Diagnosis9CmSetUrutCommand(string RegId, string Icd9CmId, int NoUrut)
    : IRequest<BrmGatewayResult<string>>;

public class Diagnosis9CmCommandHandlers(IDiagnosis9CmEmrGateway gateway)
    : IRequestHandler<AddDiagnosis9CmCommand, BrmGatewayResult<BrmAddDiagnosis9CmResultDto>>,
      IRequestHandler<RemoveDiagnosis9CmCommand, BrmGatewayResult<string>>,
      IRequestHandler<DeleteRegDiagnosis9CmCommand, BrmGatewayResult<string>>,
      IRequestHandler<Diagnosis9CmSetUrutCommand, BrmGatewayResult<string>>
{
    public Task<BrmGatewayResult<BrmAddDiagnosis9CmResultDto>> Handle(
        AddDiagnosis9CmCommand request,
        CancellationToken ct)
        => gateway.Add(new AddDiagnosis9CmRequest(request.RegId, request.Icd9CmId, request.UserrId), ct);

    public Task<BrmGatewayResult<string>> Handle(
        RemoveDiagnosis9CmCommand request,
        CancellationToken ct)
        => gateway.Remove(new RemoveDiagnosis9CmRequest(request.RegId, request.Icd9CmId), ct);

    public Task<BrmGatewayResult<string>> Handle(
        DeleteRegDiagnosis9CmCommand request,
        CancellationToken ct)
        => gateway.DeleteByRegId(new DeleteRegDiagnosis9CmRequest(request.RegId), ct);

    public Task<BrmGatewayResult<string>> Handle(
        Diagnosis9CmSetUrutCommand request,
        CancellationToken ct)
        => gateway.SetUrut(new Diagnosis9CmSetUrutRequest(request.RegId, request.Icd9CmId, request.NoUrut), ct);
}
