using Bilreg.Domain.AccountingContext.JurnalFeature;

namespace Bilreg.Application.AccountingContext.JurnalFeature;

public interface IJurnalRoReadDal
{
    JurnalRoContext LoadContext(string regId, string userId);
}
