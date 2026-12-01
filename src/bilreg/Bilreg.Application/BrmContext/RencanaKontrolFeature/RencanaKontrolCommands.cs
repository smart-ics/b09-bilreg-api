using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.RencanaKontrolFeature;

public record PatchRencanaKontrolEocCommand(
    string RencanaKontrolId,
    string EocTypeId,
    string? UserId = null)
    : IRequest<BrmGatewayResult<string>>;

public class RencanaKontrolCommandHandlers(IRencanaKontrolEmrGateway gateway)
    : IRequestHandler<PatchRencanaKontrolEocCommand, BrmGatewayResult<string>>
{
    public Task<BrmGatewayResult<string>> Handle(
        PatchRencanaKontrolEocCommand request,
        CancellationToken ct)
        => gateway.PatchEocType(
            new PatchRencanaKontrolEocRequest(request.RencanaKontrolId, request.EocTypeId, request.UserId),
            ct);
}
