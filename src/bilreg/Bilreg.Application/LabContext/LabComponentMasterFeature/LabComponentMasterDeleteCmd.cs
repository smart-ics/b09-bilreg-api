using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

public record LabComponentMasterDeleteCmd(string ComponentId)
    : IRequest, ILabComponentMasterKey;

public class LabComponentMasterDeleteHandler : IRequestHandler<LabComponentMasterDeleteCmd>
{
    private readonly ILabComponentMasterRepo _repo;

    public LabComponentMasterDeleteHandler(ILabComponentMasterRepo repo)
    {
        _repo = repo;
    }

    public Task Handle(
        LabComponentMasterDeleteCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.ComponentId, nameof(request.ComponentId));

        var existing = _repo.LoadEntity(request)
            .GetValueOrThrow($"LabComponentMaster '{request.ComponentId}' not found");

        if (existing.IsSystem)
            throw new InvalidOperationException(
                $"Komponen bawaan sistem '{existing.ComponentName}' ({existing.ComponentId}) tidak dapat dihapus. Silakan non-aktifkan saja.");

        if (_repo.IsUsed(request))
            throw new InvalidOperationException(
                $"Komponen '{existing.ComponentName}' ({existing.ComponentId}) tidak dapat dihapus karena sudah digunakan pada definisi tes, order, atau hasil laboratorium. Silakan non-aktifkan saja.");

        _repo.Delete(request);
        return Task.CompletedTask;
    }
}
