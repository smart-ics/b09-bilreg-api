using Ardalis.GuardClauses;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.LabContext.LabMasterFeature;

public record LabSpecimenMasterModel : ILabSpecimenKey
{
    public LabSpecimenMasterModel(
        string specimenId,
        string specimenCode,
        string specimenName,
        string snomedCode,
        bool isActive,
        AuditTrailType auditTrail)
    {
        Guard.Against.NullOrWhiteSpace(specimenId, nameof(specimenId));
        Guard.Against.NullOrWhiteSpace(specimenCode, nameof(specimenCode));
        Guard.Against.NullOrWhiteSpace(specimenName, nameof(specimenName));
        Guard.Against.Null(auditTrail, nameof(auditTrail));

        SpecimenId = specimenId.Trim();
        SpecimenCode = specimenCode.Trim();
        SpecimenName = specimenName.Trim();
        SnomedCode = (snomedCode ?? string.Empty).Trim();
        IsActive = isActive;
        AuditTrail = auditTrail;
    }

    public static LabSpecimenMasterModel Default =>
        new("-", "-", "-", string.Empty, false, AuditTrailType.Default);

    public static ILabSpecimenKey Key(string specimenId) =>
        new LabSpecimenMasterModel(specimenId, "-", "-", string.Empty, true, AuditTrailType.Default);

    public static LabSpecimenMasterModel Create(
        string specimenId,
        string specimenCode,
        string specimenName,
        string? snomedCode,
        bool isActive,
        string userId,
        DateTime createdAt = default)
    {
        Guard.Against.NullOrWhiteSpace(specimenId, nameof(specimenId));
        Guard.Against.NullOrWhiteSpace(specimenCode, nameof(specimenCode));
        Guard.Against.NullOrWhiteSpace(specimenName, nameof(specimenName));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        return new LabSpecimenMasterModel(
            specimenId.Trim(),
            specimenCode.Trim(),
            specimenName.Trim(),
            (snomedCode ?? string.Empty).Trim(),
            isActive,
            AuditTrailType.Create(userId, createdAt));
    }

    public LabSpecimenMasterModel Update(
        string specimenCode,
        string specimenName,
        string? snomedCode,
        bool isActive,
        string userId,
        DateTime updatedAt = default)
    {
        Guard.Against.NullOrWhiteSpace(specimenCode, nameof(specimenCode));
        Guard.Against.NullOrWhiteSpace(specimenName, nameof(specimenName));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var updatedAudit = new AuditTrailType(AuditTrail.Created, AuditTrail.Modified, AuditTrail.Voided);
        updatedAudit.Modif(userId, updatedAt);

        return new LabSpecimenMasterModel(
            SpecimenId,
            specimenCode.Trim(),
            specimenName.Trim(),
            (snomedCode ?? string.Empty).Trim(),
            isActive,
            updatedAudit);
    }

    public string SpecimenId { get; init; }
    public string SpecimenCode { get; init; }
    public string SpecimenName { get; init; }
    public string SnomedCode { get; init; }
    public bool IsActive { get; init; }
    public AuditTrailType AuditTrail { get; init; }
}
