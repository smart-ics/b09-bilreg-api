namespace Bilreg.Domain.ApotekContext.QueueFeature;

public class PharmacyServicePointModel : IPharmacyServicePointKey
{
    private PharmacyServicePointModel(
        string servicePointId,
        string layananId,
        string displayName,
        string queuePrefix,
        ServiceStageEnum serviceStage,
        IntakeScopeEnum intakeScope,
        bool active)
    {
        ServicePointId = servicePointId;
        LayananId = layananId;
        DisplayName = displayName;
        QueuePrefix = queuePrefix;
        ServiceStage = serviceStage;
        IntakeScope = intakeScope;
        Active = active;
    }

    public string ServicePointId { get; private set; }
    public string LayananId { get; private set; }
    public string DisplayName { get; private set; }
    public string QueuePrefix { get; private set; }
    public ServiceStageEnum ServiceStage { get; private set; }
    public IntakeScopeEnum IntakeScope { get; private set; }
    public bool Active { get; private set; }

    public static IPharmacyServicePointKey Key(string servicePointId)
        => new ServicePointKey(NormalizeRequired(servicePointId, nameof(servicePointId)));

    public static PharmacyServicePointModel Create(
        string servicePointId,
        string layananId,
        string displayName,
        string queuePrefix,
        ServiceStageEnum serviceStage,
        IntakeScopeEnum intakeScope)
    {
        var id = NormalizeRequired(servicePointId, nameof(servicePointId));
        var layanan = NormalizeRequired(layananId, nameof(layananId));
        var name = NormalizeRequired(displayName, nameof(displayName));
        var (normalizedPrefix, validatedScope) = ValidateStageAndScope(serviceStage, intakeScope, queuePrefix);

        return new PharmacyServicePointModel(
            id, layanan, name, normalizedPrefix, serviceStage, validatedScope, active: true);
    }

    public static PharmacyServicePointModel Rehydrate(
        string servicePointId,
        string layananId,
        string displayName,
        string queuePrefix,
        ServiceStageEnum serviceStage,
        IntakeScopeEnum intakeScope,
        bool active)
    {
        var id = NormalizeRequired(servicePointId, nameof(servicePointId));
        var layanan = layananId?.Trim() ?? string.Empty;
        var name = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim();
        var stage = Enum.IsDefined(serviceStage) ? serviceStage : ServiceStageEnum.Intake;
        var scope = stage == ServiceStageEnum.Handover
            ? IntakeScopeEnum.None
            : (Enum.IsDefined(intakeScope) && intakeScope != IntakeScopeEnum.None
                ? intakeScope
                : IntakeScopeEnum.All);
        var prefix = stage == ServiceStageEnum.Handover
            ? string.Empty
            : (queuePrefix?.Trim().ToUpperInvariant() ?? string.Empty);

        return new PharmacyServicePointModel(
            id, layanan, name, prefix, stage, scope, active);
    }

    public void Deactivate() => Active = false;

    public void Activate() => Active = true;

    public void Update(
        string displayName,
        string queuePrefix,
        ServiceStageEnum serviceStage,
        IntakeScopeEnum intakeScope)
    {
        var name = NormalizeRequired(displayName, nameof(displayName));
        var (normalizedPrefix, validatedScope) = ValidateStageAndScope(serviceStage, intakeScope, queuePrefix);

        DisplayName = name;
        QueuePrefix = normalizedPrefix;
        ServiceStage = serviceStage;
        IntakeScope = validatedScope;
    }

    private static (string Prefix, IntakeScopeEnum Scope) ValidateStageAndScope(
        ServiceStageEnum serviceStage,
        IntakeScopeEnum intakeScope,
        string queuePrefix)
    {
        if (!Enum.IsDefined(serviceStage))
            throw new ArgumentException("Invalid service stage.", nameof(serviceStage));
        if (!Enum.IsDefined(intakeScope))
            throw new ArgumentException("Invalid intake scope.", nameof(intakeScope));

        if (serviceStage == ServiceStageEnum.Intake)
        {
            if (intakeScope == IntakeScopeEnum.None)
                throw new ArgumentException("Intake service points must specify IntakeScope (Bpjs, Umum, or All).", nameof(intakeScope));

            return (NormalizePrefix(queuePrefix), intakeScope);
        }

        // Handover stage
        if (!string.IsNullOrWhiteSpace(queuePrefix))
            throw new ArgumentException("Handover service points must not define a queue prefix.", nameof(queuePrefix));
        if (intakeScope != IntakeScopeEnum.None)
            throw new ArgumentException("Handover service points must have IntakeScope = None.", nameof(intakeScope));

        return (string.Empty, IntakeScopeEnum.None);
    }

    private static string NormalizeRequired(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{paramName} is required.", paramName);
        return value.Trim();
    }

    private static string NormalizePrefix(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Queue prefix is required.", nameof(value));
        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length is < 1 or > 5)
            throw new ArgumentException("Queue prefix must be between 1 and 5 characters.", nameof(value));
        return normalized;
    }

    private sealed record ServicePointKey(string ServicePointId) : IPharmacyServicePointKey;
}
