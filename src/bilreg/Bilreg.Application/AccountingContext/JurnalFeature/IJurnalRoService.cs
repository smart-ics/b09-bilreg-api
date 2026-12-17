namespace Bilreg.Application.AccountingContext.JurnalFeature;

public interface IJurnalRoService
{
    void Generate(string regId, string userId);
    void Cancel(string regId);
}
