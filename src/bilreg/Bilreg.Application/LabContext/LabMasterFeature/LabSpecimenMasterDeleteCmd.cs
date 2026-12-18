using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabMasterFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public record LabSpecimenMasterDeleteCmd(string SpecimenId)
    : IRequest, ILabSpecimenKey;

public class LabSpecimenMasterDeleteHandler : IRequestHandler<LabSpecimenMasterDeleteCmd>
{
    private readonly ILabSpecimenMasterRepo _repo;

    public LabSpecimenMasterDeleteHandler(ILabSpecimenMasterRepo repo)
    {
        _repo = repo;
    }

    public Task Handle(
        LabSpecimenMasterDeleteCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.SpecimenId, nameof(request.SpecimenId));

        var existing = _repo.LoadEntity(request)
            .GetValueOrThrow($"LabSpecimenMaster '{request.SpecimenId}' not found");

        if (_repo.IsUsed(request))
            throw new InvalidOperationException(
                $"Master spesimen '{existing.SpecimenName}' ({existing.SpecimenId}) tidak dapat dihapus karena sudah digunakan pada definisi tes atau order laboratorium. Silakan non-aktifkan saja.");

        _repo.Delete(request);
        return Task.CompletedTask;
    }
}
