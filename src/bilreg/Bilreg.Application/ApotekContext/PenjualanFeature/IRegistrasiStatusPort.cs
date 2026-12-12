namespace Bilreg.Application.ApotekContext.PenjualanFeature;

/// <summary>
/// Cross-context port to check whether a linked patient registration
/// is discharged (keluar), voided, or missing in AdmisiContext.
/// </summary>
public interface IRegistrasiStatusPort
{
    /// <summary>
    /// Returns true if the registration is discharged, voided, or cannot be found.
    /// Returns false when regId is empty/whitespace (WalkInOTC) or registration is active.
    /// </summary>
    bool IsRegKeluar(string? regId);
}

/// <summary>
/// Test/fallback double that always treats registrations as active (not keluar).
/// </summary>
public class AllowRegistrasiStatusPort : IRegistrasiStatusPort
{
    public bool IsRegKeluar(string? regId) => false;
}

/// <summary>
/// Test/fallback double that always treats registrations as closed/keluar (fail-closed).
/// </summary>
public class DenyRegistrasiStatusPort : IRegistrasiStatusPort
{
    public bool IsRegKeluar(string? regId) => true;
}
