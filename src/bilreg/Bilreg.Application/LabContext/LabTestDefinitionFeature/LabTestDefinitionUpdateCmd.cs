using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabTestDefinitionFeature;

public record LabTestDefinitionUpdateCmd(
    string TestDefinitionId,
    string TarifId,
    string TarifCode,
    string TarifName,
    string LabTestCode,
    string LabTestName,
    string SpecimenType,
    VacutainerTypeEnum VacutainerType,
    bool IsActive,
    string UserId,
    IReadOnlyList<LabTestComponentInput> Components,
    LaboratoryServiceType ServiceType = LaboratoryServiceType.ClinicalPathology,
    string DisciplineId = "",
    string TestGroupId = "",
    string? SpecimenId = null,
    string? SnomedSpecimenCode = null)
    : IRequest, ILabTestDefinitionKey;

public class LabTestDefinitionUpdateHandler : IRequestHandler<LabTestDefinitionUpdateCmd>
{
    private readonly ILabTestDefinitionRepo _definitionRepo;
    private readonly ILabComponentMasterRepo _componentMasterRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly ILabSpecimenMasterRepo? _specimenMasterRepo;

    public LabTestDefinitionUpdateHandler(
        ILabTestDefinitionRepo definitionRepo,
        ILabComponentMasterRepo componentMasterRepo,
        ITglJamProvider tglJamProvider,
        ILabSpecimenMasterRepo? specimenMasterRepo = null)
    {
        _definitionRepo = definitionRepo;
        _componentMasterRepo = componentMasterRepo;
        _tglJamProvider = tglJamProvider;
        _specimenMasterRepo = specimenMasterRepo;
    }

    public Task Handle(LabTestDefinitionUpdateCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.TestDefinitionId, nameof(request.TestDefinitionId));
        Guard.Against.NullOrWhiteSpace(request.TarifId, nameof(request.TarifId));
        Guard.Against.NullOrWhiteSpace(request.LabTestCode, nameof(request.LabTestCode));
        Guard.Against.NullOrWhiteSpace(request.LabTestName, nameof(request.LabTestName));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.Null(request.Components);

        if (!LabMasterIdFormat.IsValidLtd(request.TestDefinitionId))
            throw new ArgumentException(
                "LAB_INVALID_LTD_FORMAT: TestDefinitionId must be LTD + 4 uppercase hex.",
                nameof(request.TestDefinitionId));

        var existing = _definitionRepo.LoadEntity(request)
            .GetValueOrThrow($"LabTestDefinition '{request.TestDefinitionId}' not found");

        LabTestDefinitionSupport.EnsureNoActiveTarifConflict(
            _definitionRepo, request.TarifId, request.IsActive, request.TestDefinitionId);

        var catalog = LabTestDefinitionSupport.BuildComponentCatalog(
            _componentMasterRepo, request.Components);
        var components = LabTestDefinitionSupport.ToComponentModels(request.Components);

        var snomedSpecimenCode = request.SnomedSpecimenCode;
        if (!string.IsNullOrWhiteSpace(request.SpecimenId)
            && string.IsNullOrWhiteSpace(snomedSpecimenCode)
            && _specimenMasterRepo is not null)
        {
            var specimen = _specimenMasterRepo.LoadEntity(LabSpecimenMasterModel.Key(request.SpecimenId.Trim()));
            if (specimen.HasValue)
                snomedSpecimenCode = specimen.Value.SnomedCode;
        }

        var updated = existing.ApplyUpdate(
            request.TarifId,
            request.TarifCode,
            request.TarifName,
            request.LabTestCode,
            request.LabTestName,
            request.SpecimenType,
            request.VacutainerType,
            request.IsActive,
            components,
            request.UserId,
            _tglJamProvider.Now,
            catalog,
            request.ServiceType,
            request.DisciplineId,
            request.TestGroupId,
            request.SpecimenId,
            snomedSpecimenCode);

        _definitionRepo.SaveChanges(updated);
        return Task.CompletedTask;
    }
}
