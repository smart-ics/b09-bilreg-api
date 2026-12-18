using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabTestDefinitionFeature;

public record LabTestDefinitionDeleteCmd(string TestDefinitionId)
    : IRequest, ILabTestDefinitionKey;

public class LabTestDefinitionDeleteHandler : IRequestHandler<LabTestDefinitionDeleteCmd>
{
    private readonly ILabTestDefinitionRepo _definitionRepo;

    public LabTestDefinitionDeleteHandler(ILabTestDefinitionRepo definitionRepo)
    {
        _definitionRepo = definitionRepo;
    }

    public Task Handle(
        LabTestDefinitionDeleteCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.TestDefinitionId, nameof(request.TestDefinitionId));

        var existing = _definitionRepo.LoadEntity(request)
            .GetValueOrThrow($"LabTestDefinition '{request.TestDefinitionId}' not found");

        if (_definitionRepo.IsUsed(request))
            throw new InvalidOperationException(
                $"Definisi tes '{existing.LabTestName}' ({existing.TestDefinitionId}) tidak dapat dihapus karena sudah digunakan pada order laboratorium. Silakan non-aktifkan saja.");

        _definitionRepo.Delete(request);
        return Task.CompletedTask;
    }
}
