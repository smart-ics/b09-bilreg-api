using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.RadContext.RadExpertiseFeature;

public class RadExpertiseTemplateModel
{
    public const string TemplateNoPrefix = "RET";

    public string TemplateId { get; private set; }
    public string TemplateName { get; private set; }
    public RadModalityEnum Modality { get; private set; }
    public string TarifId { get; private set; }
    public string TarifName { get; private set; }
    public string FindingsTemplate { get; private set; }
    public string ImpressionTemplate { get; private set; }
    public string RecommendationTemplate { get; private set; }
    public string OwnerUserId { get; private set; }
    public bool IsActive { get; private set; }
    public AuditTrailType AuditTrail { get; private set; }

    private RadExpertiseTemplateModel(
        string templateId,
        string templateName,
        RadModalityEnum modality,
        string tarifId,
        string tarifName,
        string findingsTemplate,
        string impressionTemplate,
        string recommendationTemplate,
        string ownerUserId,
        bool isActive,
        AuditTrailType auditTrail)
    {
        TemplateId = templateId;
        TemplateName = templateName;
        Modality = modality;
        TarifId = tarifId;
        TarifName = tarifName;
        FindingsTemplate = findingsTemplate;
        ImpressionTemplate = impressionTemplate;
        RecommendationTemplate = recommendationTemplate;
        OwnerUserId = ownerUserId;
        IsActive = isActive;
        AuditTrail = auditTrail;
    }

    public static RadExpertiseTemplateModel Create(
        string templateId,
        string templateName,
        string modality,
        string? tarifId,
        string? tarifName,
        string? findingsTemplate,
        string? impressionTemplate,
        string? recommendationTemplate,
        AuditInfoType created,
        string? ownerUserId = null)
    {
        if (string.IsNullOrWhiteSpace(templateId))
            throw new ArgumentException("TemplateId wajib diisi.", nameof(templateId));

        var validatedName = ValidateTemplateName(templateName);
        var parsedModality = ParseModality(modality);

        var auditInfo = created ?? AuditInfoType.Default;
        var auditTrail = new AuditTrailType(auditInfo, auditInfo, AuditInfoType.Default);

        return new RadExpertiseTemplateModel(
            templateId: templateId.Trim(),
            templateName: validatedName,
            modality: parsedModality,
            tarifId: (tarifId ?? string.Empty).Trim(),
            tarifName: (tarifName ?? string.Empty).Trim(),
            findingsTemplate: findingsTemplate ?? string.Empty,
            impressionTemplate: impressionTemplate ?? string.Empty,
            recommendationTemplate: recommendationTemplate ?? string.Empty,
            ownerUserId: (ownerUserId ?? string.Empty).Trim(),
            isActive: true,
            auditTrail: auditTrail);
    }

    public static RadExpertiseTemplateModel Rehydrate(
        string templateId,
        string templateName,
        string modality,
        string tarifId,
        string tarifName,
        string findingsTemplate,
        string impressionTemplate,
        string recommendationTemplate,
        bool isActive,
        AuditTrailType auditTrail,
        string ownerUserId = "")
    {
        return new RadExpertiseTemplateModel(
            templateId: templateId ?? string.Empty,
            templateName: templateName ?? string.Empty,
            modality: ParseModality(modality),
            tarifId: tarifId ?? string.Empty,
            tarifName: tarifName ?? string.Empty,
            findingsTemplate: findingsTemplate ?? string.Empty,
            impressionTemplate: impressionTemplate ?? string.Empty,
            recommendationTemplate: recommendationTemplate ?? string.Empty,
            ownerUserId: (ownerUserId ?? string.Empty).Trim(),
            isActive: isActive,
            auditTrail: auditTrail ?? AuditTrailType.Default);
    }

    public void Update(
        string templateName,
        string modality,
        string? tarifId,
        string? tarifName,
        string? findingsTemplate,
        string? impressionTemplate,
        string? recommendationTemplate,
        bool isActive,
        AuditInfoType updated,
        string? ownerUserId = null)
    {
        TemplateName = ValidateTemplateName(templateName);
        Modality = ParseModality(modality);
        TarifId = (tarifId ?? string.Empty).Trim();
        TarifName = (tarifName ?? string.Empty).Trim();
        FindingsTemplate = findingsTemplate ?? string.Empty;
        ImpressionTemplate = impressionTemplate ?? string.Empty;
        RecommendationTemplate = recommendationTemplate ?? string.Empty;
        if (ownerUserId is not null)
            OwnerUserId = ownerUserId.Trim();
        IsActive = isActive;
        AuditTrail = new AuditTrailType(AuditTrail.Created, updated ?? AuditInfoType.Default, AuditTrail.Voided);
    }

    public void SetActive(bool isActive, AuditInfoType updated)
    {
        IsActive = isActive;
        AuditTrail = new AuditTrailType(AuditTrail.Created, updated ?? AuditInfoType.Default, AuditTrail.Voided);
    }

    public static string ValidateTemplateName(string templateName)
    {
        if (string.IsNullOrWhiteSpace(templateName))
            throw new ArgumentException("TemplateName wajib diisi.", nameof(templateName));

        var trimmed = templateName.Trim();
        if (trimmed.Length > 100)
            throw new ArgumentException("TemplateName maksimal 100 karakter.", nameof(templateName));

        return trimmed;
    }

    public static RadModalityEnum ParseModality(string modality)
    {
        if (string.IsNullOrWhiteSpace(modality))
            throw new ArgumentException("Modality wajib diisi.", nameof(modality));

        var normalized = modality.Trim().ToUpperInvariant() switch
        {
            "MRI" => "MR",
            "USG" => "US",
            var other => other
        };

        if (!Enum.TryParse<RadModalityEnum>(normalized, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed))
        {
            throw new ArgumentException(
                $"Modality '{modality}' tidak valid. Nilai yang didukung: CR, DX, CT, MR, US.",
                nameof(modality));
        }

        return parsed;
    }
}
