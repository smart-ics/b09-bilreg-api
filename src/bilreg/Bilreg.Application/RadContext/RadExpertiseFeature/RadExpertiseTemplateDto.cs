using Bilreg.Domain.RadContext.RadExpertiseFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Application.RadContext.RadExpertiseFeature;

public record RadExpertiseTemplateDto(
    string TemplateId,
    string TemplateName,
    string Modality,
    string TarifId,
    string TarifName,
    string FindingsTemplate,
    string ImpressionTemplate,
    string RecommendationTemplate,
    bool IsActive,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate,
    string OwnerUserId = "")
{
    public static RadExpertiseTemplateDto FromModel(RadExpertiseTemplateModel model)
        => new(
            TemplateId: model.TemplateId,
            TemplateName: model.TemplateName,
            Modality: model.Modality.ToString(),
            TarifId: model.TarifId,
            TarifName: model.TarifName,
            FindingsTemplate: model.FindingsTemplate,
            ImpressionTemplate: model.ImpressionTemplate,
            RecommendationTemplate: model.RecommendationTemplate,
            IsActive: model.IsActive,
            CrtUser: model.AuditTrail.Created.UserId,
            CrtDate: model.AuditTrail.Created.Timestamp,
            UpdUser: model.AuditTrail.Modified.UserId,
            UpdDate: model.AuditTrail.Modified.Timestamp,
            OwnerUserId: model.OwnerUserId);

    public RadExpertiseTemplateModel ToModel()
        => RadExpertiseTemplateModel.Rehydrate(
            templateId: TemplateId,
            templateName: TemplateName,
            modality: Modality,
            tarifId: TarifId,
            tarifName: TarifName,
            findingsTemplate: FindingsTemplate,
            impressionTemplate: ImpressionTemplate,
            recommendationTemplate: RecommendationTemplate,
            isActive: IsActive,
            auditTrail: new AuditTrailType(
                new AuditInfoType(CrtUser, CrtDate),
                new AuditInfoType(UpdUser, UpdDate),
                AuditInfoType.Default),
            ownerUserId: OwnerUserId);
}
