using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;

namespace Bilreg.Infrastructure.ApotekContext.PenjualanFeature;

/// <summary>
/// Evaluates ta_registrasi discharge/void status directly from RegDto
/// (fd_tgl_keluar / fd_tgl_void) without AuditInfoType normalization.
/// </summary>
public sealed class RegistrasiStatusAdapter : IRegistrasiStatusPort
{
    private const string SentinelEmptyDate = "3000-01-01";
    private readonly IRegDal _regDal;

    public RegistrasiStatusAdapter(IRegDal regDal)
    {
        _regDal = regDal;
    }

    public bool IsRegKeluar(string? regId)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return false;

        var dto = _regDal.GetData(RegModel.Key(regId));
        if (dto is null)
            return true;

        return IsPopulatedDate(dto.fd_tgl_void) || IsPopulatedDate(dto.fd_tgl_keluar);
    }

    private static bool IsPopulatedDate(string? value)
        => !string.IsNullOrWhiteSpace(value) && value.Trim() != SentinelEmptyDate;
}
