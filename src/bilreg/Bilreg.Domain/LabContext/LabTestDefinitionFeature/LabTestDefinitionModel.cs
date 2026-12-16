using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.LabContext.LabTestDefinitionFeature;

public record LabTestDefinitionModel : ILabTestDefinitionKey
{
    private readonly List<LabTestComponentModel> _components;

    #region CREATION

    public LabTestDefinitionModel(
        string testDefinitionId,
        string tarifId,
        string tarifCode,
        string tarifName,
        string labTestCode,
        string labTestName,
        string specimenType,
        VacutainerTypeEnum vacutainerType,
        bool isActive,
        AuditTrailType auditTrail,
        IEnumerable<LabTestComponentModel> components,
        LaboratoryServiceType serviceType = LaboratoryServiceType.ClinicalPathology,
        string disciplineId = "",
        string testGroupId = "",
        string? specimenId = null,
        string? snomedSpecimenCode = null)
    {
        Guard.Against.NullOrWhiteSpace(testDefinitionId, nameof(testDefinitionId));
        Guard.Against.NullOrWhiteSpace(tarifId, nameof(tarifId));
        Guard.Against.NullOrWhiteSpace(labTestCode, nameof(labTestCode));
        Guard.Against.NullOrWhiteSpace(labTestName, nameof(labTestName));
        Guard.Against.Null(auditTrail);

        if (testDefinitionId != "-" && !LabMasterIdFormat.IsValidLtd(testDefinitionId))
            throw new ArgumentException(
                "LAB_INVALID_LTD_FORMAT: TestDefinitionId must be LTD + 4 uppercase hex.",
                nameof(testDefinitionId));

        if (!Enum.IsDefined(typeof(VacutainerTypeEnum), vacutainerType))
            throw new ArgumentException("VacutainerType is not valid.", nameof(vacutainerType));

        if (!Enum.IsDefined(typeof(LaboratoryServiceType), serviceType))
            throw new ArgumentException("ServiceType is not valid.", nameof(serviceType));

        TestDefinitionId = testDefinitionId;
        TarifId = tarifId;
        TarifCode = tarifCode ?? string.Empty;
        TarifName = tarifName ?? string.Empty;
        LabTestCode = labTestCode;
        LabTestName = labTestName;
        SpecimenType = specimenType ?? string.Empty;
        VacutainerType = vacutainerType;
        IsActive = isActive;
        AuditTrail = auditTrail;
        _components = components?.ToList() ?? [];
        ServiceType = serviceType;
        DisciplineId = disciplineId ?? string.Empty;
        TestGroupId = testGroupId ?? string.Empty;
        SpecimenId = string.IsNullOrWhiteSpace(specimenId) ? null : specimenId.Trim();
        SnomedSpecimenCode = string.IsNullOrWhiteSpace(snomedSpecimenCode) ? null : snomedSpecimenCode.Trim();
    }

    public static LabTestDefinitionModel Default =>
        new("-", "-", "-", "-", "-", "-", "-", VacutainerTypeEnum.Edta, false,
            AuditTrailType.Default, [], LaboratoryServiceType.ClinicalPathology, string.Empty, string.Empty);

    public static ILabTestDefinitionKey Key(string testDefinitionId) =>
        new LabTestDefinitionModel(testDefinitionId, "-", "-", "-", "-", "-", "-", VacutainerTypeEnum.Edta, false,
            AuditTrailType.Default, [], LaboratoryServiceType.ClinicalPathology, string.Empty, string.Empty);

    public static LabTestDefinitionModel Load(
        string testDefinitionId,
        string tarifId,
        string tarifCode,
        string tarifName,
        string labTestCode,
        string labTestName,
        string specimenType,
        VacutainerTypeEnum vacutainerType,
        bool isActive,
        AuditTrailType auditTrail,
        IEnumerable<LabTestComponentModel> components,
        LaboratoryServiceType serviceType = LaboratoryServiceType.ClinicalPathology,
        string disciplineId = "",
        string testGroupId = "",
        string? specimenId = null,
        string? snomedSpecimenCode = null)
        => new(
            testDefinitionId,
            tarifId,
            tarifCode,
            tarifName,
            labTestCode,
            labTestName,
            specimenType,
            vacutainerType,
            isActive,
            auditTrail,
            components,
            serviceType,
            disciplineId,
            testGroupId,
            specimenId,
            snomedSpecimenCode);

    public static LabTestDefinitionModel CreateNew(
        string testDefinitionId,
        string tarifId,
        string tarifCode,
        string tarifName,
        string labTestCode,
        string labTestName,
        string specimenType,
        VacutainerTypeEnum vacutainerType,
        bool isActive,
        string userId,
        DateTime createdAt,
        IEnumerable<LabTestComponentModel> components,
        IReadOnlyDictionary<string, LabComponentMasterModel> componentCatalog,
        LaboratoryServiceType serviceType = LaboratoryServiceType.ClinicalPathology,
        string disciplineId = "",
        string testGroupId = "",
        string? specimenId = null,
        string? snomedSpecimenCode = null)
    {
        var model = new LabTestDefinitionModel(
            testDefinitionId,
            tarifId,
            tarifCode,
            tarifName,
            labTestCode,
            labTestName,
            specimenType,
            vacutainerType,
            isActive,
            AuditTrailType.Create(userId, createdAt),
            components,
            serviceType,
            disciplineId,
            testGroupId,
            specimenId,
            snomedSpecimenCode);

        model.ValidateComponentStructure(componentCatalog);
        if (isActive)
            model.ValidateActiveInvariants(componentCatalog);

        return model;
    }

    #endregion

    public string TestDefinitionId { get; init; }
    public string TarifId { get; init; }
    public string TarifCode { get; init; }
    public string TarifName { get; init; }
    public string LabTestCode { get; init; }
    public string LabTestName { get; init; }
    public string SpecimenType { get; init; }
    public VacutainerTypeEnum VacutainerType { get; init; }
    public bool IsActive { get; init; }
    public AuditTrailType AuditTrail { get; init; }
    public LaboratoryServiceType ServiceType { get; init; }
    public string DisciplineId { get; init; }
    public string TestGroupId { get; init; }
    public string? SpecimenId { get; init; }
    public string? SnomedSpecimenCode { get; init; }

    public IEnumerable<LabTestComponentModel> Components => _components;

    public LabTestDefinitionModel ApplyUpdate(
        string tarifId,
        string tarifCode,
        string tarifName,
        string labTestCode,
        string labTestName,
        string specimenType,
        VacutainerTypeEnum vacutainerType,
        bool isActive,
        IEnumerable<LabTestComponentModel> components,
        string userId,
        DateTime updatedAt,
        IReadOnlyDictionary<string, LabComponentMasterModel> componentCatalog,
        LaboratoryServiceType serviceType = LaboratoryServiceType.ClinicalPathology,
        string disciplineId = "",
        string testGroupId = "",
        string? specimenId = null,
        string? snomedSpecimenCode = null)
    {
        var model = new LabTestDefinitionModel(
            TestDefinitionId,
            tarifId,
            tarifCode,
            tarifName,
            labTestCode,
            labTestName,
            specimenType,
            vacutainerType,
            isActive,
            ModifiedAudit(AuditTrail, userId, updatedAt),
            components,
            serviceType,
            disciplineId,
            testGroupId,
            specimenId,
            snomedSpecimenCode);

        model.ValidateComponentStructure(componentCatalog);
        if (isActive)
            model.ValidateActiveInvariants(componentCatalog);

        return model;
    }

    public LabTestDefinitionModel Activate(
        string userId,
        DateTime activatedAt,
        IReadOnlyDictionary<string, LabComponentMasterModel> componentCatalog)
    {
        if (IsActive)
            return this;

        var model = new LabTestDefinitionModel(
            TestDefinitionId,
            TarifId,
            TarifCode,
            TarifName,
            LabTestCode,
            LabTestName,
            SpecimenType,
            VacutainerType,
            true,
            ModifiedAudit(AuditTrail, userId, activatedAt),
            _components,
            ServiceType,
            DisciplineId,
            TestGroupId,
            SpecimenId,
            SnomedSpecimenCode);

        model.ValidateActiveInvariants(componentCatalog);
        return model;
    }

    public LabTestDefinitionModel Deactivate(string userId, DateTime deactivatedAt)
    {
        if (!IsActive)
            return this;

        return new LabTestDefinitionModel(
            TestDefinitionId,
            TarifId,
            TarifCode,
            TarifName,
            LabTestCode,
            LabTestName,
            SpecimenType,
            VacutainerType,
            false,
            ModifiedAudit(AuditTrail, userId, deactivatedAt),
            _components,
            ServiceType,
            DisciplineId,
            TestGroupId,
            SpecimenId,
            SnomedSpecimenCode);
    }

    private static AuditTrailType ModifiedAudit(AuditTrailType current, string userId, DateTime modifiedAt = default)
    {
        var audit = new AuditTrailType(current.Created, current.Modified, current.Voided);
        audit.Modif(userId, modifiedAt);
        return audit;
    }

    public void ValidateForOrderResolution(IReadOnlyDictionary<string, LabComponentMasterModel> componentCatalog)
    {
        if (!IsActive)
            throw new InvalidOperationException(
                $"LAB_TEST_DEFINITION_INACTIVE: LabTestDefinition '{TestDefinitionId}' is inactive.");

        ValidateActiveInvariants(componentCatalog);
    }

    private void ValidateComponentStructure(IReadOnlyDictionary<string, LabComponentMasterModel> componentCatalog)
    {
        if (_components.Count == 0)
            return;

        if (_components.GroupBy(x => x.SequenceNo).Any(g => g.Count() > 1))
            throw new InvalidOperationException(
                "LAB_DUPLICATE_SEQUENCE: SequenceNo must be unique within a LabTestDefinition.");

        if (_components.GroupBy(x => x.ComponentId).Any(g => g.Count() > 1))
            throw new InvalidOperationException(
                "LAB_DUPLICATE_COMPONENT: ComponentId must be unique within a LabTestDefinition.");

        foreach (var line in _components)
        {
            if (!componentCatalog.TryGetValue(line.ComponentId, out var master))
                throw new InvalidOperationException(
                    $"LAB_COMPONENT_NOT_FOUND: LabComponentMaster '{line.ComponentId}' not found.");

            if (!master.IsActive)
                throw new InvalidOperationException(
                    $"LAB_COMPONENT_INACTIVE: LabComponentMaster '{line.ComponentId}' is inactive.");
        }
    }

    private void ValidateActiveInvariants(IReadOnlyDictionary<string, LabComponentMasterModel> componentCatalog)
    {
        if (_components.Count == 0)
            throw new InvalidOperationException(
                "LAB_TEST_DEFINITION_EMPTY_COMPONENTS: Active LabTestDefinition must contain at least one LabTestComponent.");

        ValidateComponentStructure(componentCatalog);
    }
}

public interface ILabTestDefinitionKey
{
    string TestDefinitionId { get; }
}
