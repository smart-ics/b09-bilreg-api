namespace Bilreg.Domain.ApotekContext.QueueFeature;

public class PharmacyWorkstationModel : IPharmacyWorkstationKey
{
    private PharmacyWorkstationModel(
        string workstationId,
        string layananId,
        WorkstationTypeEnum workstationType,
        string displayName,
        bool active)
    {
        WorkstationId = workstationId;
        LayananId = layananId;
        WorkstationType = workstationType;
        DisplayName = displayName;
        Active = active;
    }

    public string WorkstationId { get; private set; }
    public string LayananId { get; private set; }
    public WorkstationTypeEnum WorkstationType { get; private set; }
    public string DisplayName { get; private set; }
    public bool Active { get; private set; }

    public static IPharmacyWorkstationKey Key(string workstationId)
        => new WorkstationKey(NormalizeRequired(workstationId, nameof(workstationId), 50));

    public static PharmacyWorkstationModel Create(
        string workstationId,
        string layananId,
        WorkstationTypeEnum workstationType,
        string displayName)
    {
        var id = NormalizeRequired(workstationId, nameof(workstationId), 50);
        var layanan = NormalizeRequired(layananId, nameof(layananId), 5);
        if (!Enum.IsDefined(workstationType))
            throw new ArgumentException("Invalid workstation type.", nameof(workstationType));
        var name = NormalizeRequired(displayName, nameof(displayName), 50);

        return new PharmacyWorkstationModel(id, layanan, workstationType, name, active: true);
    }

    public static PharmacyWorkstationModel Rehydrate(
        string workstationId,
        string layananId,
        WorkstationTypeEnum workstationType,
        string displayName,
        bool active)
    {
        var id = NormalizeRequired(workstationId, nameof(workstationId), 50);
        var layanan = layananId?.Trim() ?? string.Empty;
        if (layanan.Length > 5) layanan = layanan[..5];
        var type = Enum.IsDefined(workstationType) ? workstationType : WorkstationTypeEnum.Operator;
        var name = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim();
        if (name.Length > 50) name = name[..50];

        return new PharmacyWorkstationModel(id, layanan, type, name, active);
    }

    public void Update(string layananId, WorkstationTypeEnum workstationType, string displayName)
    {
        var layanan = NormalizeRequired(layananId, nameof(layananId), 5);
        if (!Enum.IsDefined(workstationType))
            throw new ArgumentException("Invalid workstation type.", nameof(workstationType));
        var name = NormalizeRequired(displayName, nameof(displayName), 50);

        LayananId = layanan;
        WorkstationType = workstationType;
        DisplayName = name;
    }

    public void Activate() => Active = true;

    public void Deactivate() => Active = false;

    private static string NormalizeRequired(string value, string paramName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{paramName} is required.", paramName);
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new ArgumentException($"{paramName} must not exceed {maxLength} characters.", paramName);
        return trimmed;
    }

    private sealed record WorkstationKey(string WorkstationId) : IPharmacyWorkstationKey;
}
