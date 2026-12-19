namespace Bilreg.Application.RadContext.RadExpertiseFeature;

public interface IRadExpertiseTemplateDal
{
    RadExpertiseTemplateDto? GetData(string templateId);
    IEnumerable<RadExpertiseTemplateDto> ListData(
        string? modality = null,
        string? tarifId = null,
        bool activeOnly = true,
        string? ownerUserId = null,
        bool includeGlobal = true);
    void Insert(RadExpertiseTemplateDto dto);
    void Update(RadExpertiseTemplateDto dto);
    void Delete(string templateId);
}
