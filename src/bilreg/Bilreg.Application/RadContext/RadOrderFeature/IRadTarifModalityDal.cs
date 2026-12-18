namespace Bilreg.Application.RadContext.RadOrderFeature;

public interface IRadTarifModalityDal
{
    RadTarifModalityDto? GetData(string tarifId);
    IEnumerable<RadTarifModalityDto> ListByModality(string modality);
    IEnumerable<RadTarifModalityDto> ListActive();
    IEnumerable<RadTarifModalityDto> ListAll(string? modality = null);
    void Insert(RadTarifModalityDto dto);
    void Update(RadTarifModalityDto dto);
    void Delete(string tarifId);
    bool IsTarifUsed(string tarifId);
}
