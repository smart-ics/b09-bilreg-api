using System.Text.Json;

namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public sealed class WhoChecklistModel
{
    private static readonly DateTime SentinelDate = new(3000, 1, 1);

    public WhoChecklistModel(
        bool statusTimeOut,
        bool statusSignOut,
        bool kelengkapanKassa,
        string? pengambilanSpesimen = null,
        DateTime? completedAt = null)
    {
        if (!statusTimeOut && statusSignOut)
            throw new KmoBusinessException(
                "KMO_SAFETY_CHECKLIST_INCOMPLETE",
                "WHO Sign-Out tidak dapat selesai sebelum Time-Out.",
                422);

        if (completedAt.HasValue)
        {
            ValidateCompletedAt(completedAt.Value, statusTimeOut && statusSignOut && kelengkapanKassa);
        }

        StatusTimeOut = statusTimeOut;
        StatusSignOut = statusSignOut;
        KelengkapanKassa = kelengkapanKassa;
        PengambilanSpesimen = string.IsNullOrWhiteSpace(pengambilanSpesimen)
            ? null
            : pengambilanSpesimen.Trim();
        CompletedAt = completedAt;
    }

    public static WhoChecklistModel Default => new(false, false, false, null, null);

    public bool StatusTimeOut { get; private set; }
    public bool StatusSignOut { get; private set; }
    public bool KelengkapanKassa { get; private set; }
    public string? PengambilanSpesimen { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public bool IsComplete => StatusTimeOut && StatusSignOut && KelengkapanKassa;

    public void Complete(DateTime completedAt)
    {
        ValidateCompletedAt(completedAt, IsComplete);
        CompletedAt = completedAt;
    }

    public void ValidateForRoomOut()
    {
        if (!IsComplete)
            throw new KmoBusinessException(
                "KMO_SAFETY_CHECKLIST_INCOMPLETE",
                "WHO Checklist belum lengkap (Time-Out, Sign-Out, dan kelengkapan kassa wajib selesai).",
                422);
    }

    public string ToJson()
    {
        var payload = new Dictionary<string, object?>
        {
            ["TimeOutComplete"] = StatusTimeOut,
            ["SignOutComplete"] = StatusSignOut,
            ["GauzeAndInstrumentCountMatch"] = KelengkapanKassa,
            ["SpecimenReference"] = PengambilanSpesimen,
            ["CompletedAt"] = CompletedAt
        };
        return JsonSerializer.Serialize(payload);
    }

    public static WhoChecklistModel? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            var root = doc.RootElement;
            var hasTimeOut = TryGetBool(root, "TimeOutComplete", out var timeOut)
                             || TryGetBool(root, "StatusTimeOut", out timeOut);
            var hasSignOut = TryGetBool(root, "SignOutComplete", out var signOut)
                             || TryGetBool(root, "StatusSignOut", out signOut);
            var hasKassa = TryGetBool(root, "GauzeAndInstrumentCountMatch", out var kassa)
                           || TryGetBool(root, "KelengkapanKassa", out kassa);

            if (!hasTimeOut && !hasSignOut && !hasKassa)
                return null;

            var specimen = TryGetString(root, "SpecimenReference")
                           ?? TryGetString(root, "PengambilanSpesimen");

            DateTime? completedAt = null;
            var completedAtRaw = TryGetString(root, "CompletedAt");
            if (!string.IsNullOrWhiteSpace(completedAtRaw) &&
                DateTime.TryParse(completedAtRaw, out var parsedDate) &&
                parsedDate != default &&
                parsedDate.Year < 3000)
            {
                completedAt = parsedDate;
            }

            if (completedAt.HasValue && !(timeOut && signOut && kassa))
                completedAt = null;

            if (!timeOut && signOut)
                return null;

            return new WhoChecklistModel(timeOut, signOut, kassa, specimen, completedAt);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void ValidateCompletedAt(DateTime completedAt, bool isComplete)
    {
        if (completedAt == default || completedAt >= SentinelDate)
            throw new KmoBusinessException(
                "KMO_INVALID_TIMESTAMP",
                "Waktu penyelesaian WHO Checklist tidak valid.",
                422);

        if (!isComplete)
            throw new KmoBusinessException(
                "KMO_SAFETY_CHECKLIST_INCOMPLETE",
                "WHO Checklist belum lengkap untuk ditetapkan selesai.",
                422);
    }

    private static bool TryGetBool(JsonElement root, string propertyName, out bool value)
    {
        foreach (var prop in root.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.True)
                {
                    value = true;
                    return true;
                }
                if (prop.Value.ValueKind == JsonValueKind.False)
                {
                    value = false;
                    return true;
                }
            }
        }

        value = false;
        return false;
    }

    private static string? TryGetString(JsonElement root, string propertyName)
    {
        foreach (var prop in root.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase) &&
                prop.Value.ValueKind == JsonValueKind.String)
            {
                return prop.Value.GetString();
            }
        }

        return null;
    }
}
