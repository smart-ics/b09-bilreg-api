using System.Text.Json;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.BedUsageContext.KamarOperasiFeature;

public sealed class ActualTeamModel
{
    public ActualTeamModel(
        string operatorId,
        string anesthesiologistId,
        IEnumerable<string> nurseTeamIds,
        IEnumerable<string>? assistantIds = null,
        AuditTrailType? auditTrail = null)
    {
        OperatorId = ValidateRequiredId(operatorId, "OperatorId wajib diisi.");
        AnesthesiologistId = ValidateRequiredId(anesthesiologistId, "AnesthesiologistId wajib diisi.");
        NurseTeamIds = NormalizeNurseIds(nurseTeamIds);
        AssistantIds = NormalizeAssistantIds(assistantIds);
        AuditTrail = auditTrail ?? AuditTrailType.Default;
    }

    public static ActualTeamModel Create(
        string operatorId,
        string anesthesiologistId,
        IEnumerable<string> nurseTeamIds,
        IEnumerable<string>? assistantIds,
        string actorId,
        DateTime timestamp)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            throw new KmoBusinessException("KMO_INVALID_ACTOR", "ActorId wajib diisi.", 422);
        if (timestamp == default || timestamp.Year >= 3000)
            throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Timestamp audit tidak valid.", 422);

        return new ActualTeamModel(
            operatorId,
            anesthesiologistId,
            nurseTeamIds,
            assistantIds,
            AuditTrailType.Create(actorId.Trim(), timestamp));
    }

    public string OperatorId { get; private set; }
    public string AnesthesiologistId { get; private set; }
    public string[] NurseTeamIds { get; private set; }
    public string[] AssistantIds { get; private set; }
    public AuditTrailType AuditTrail { get; private set; }

    public bool HasCoreTeam() =>
        !string.IsNullOrWhiteSpace(OperatorId) &&
        !string.IsNullOrWhiteSpace(AnesthesiologistId) &&
        NurseTeamIds.Length >= 1;

    public void UpdateTeam(
        string operatorId,
        string anesthesiologistId,
        IEnumerable<string> nurseTeamIds,
        IEnumerable<string>? assistantIds,
        string actorId,
        DateTime timestamp)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            throw new KmoBusinessException("KMO_INVALID_ACTOR", "ActorId wajib diisi.", 422);
        if (timestamp == default || timestamp.Year >= 3000)
            throw new KmoBusinessException("KMO_INVALID_TIMESTAMP", "Timestamp audit tidak valid.", 422);

        OperatorId = ValidateRequiredId(operatorId, "OperatorId wajib diisi.");
        AnesthesiologistId = ValidateRequiredId(anesthesiologistId, "AnesthesiologistId wajib diisi.");
        NurseTeamIds = NormalizeNurseIds(nurseTeamIds);
        AssistantIds = NormalizeAssistantIds(assistantIds);
        AuditTrail.Modif(actorId.Trim(), timestamp);
    }

    public IReadOnlyList<(string ActorId, string Role, bool CoreTeam)> ToTeamMembers()
    {
        var members = new List<(string ActorId, string Role, bool CoreTeam)>
        {
            (OperatorId, "OPERATOR", true),
            (AnesthesiologistId, "ANESTHESIOLOGIST", true)
        };
        members.AddRange(NurseTeamIds.Select(id => (id, "NURSE", true)));
        members.AddRange(AssistantIds.Select(id => (id, "ASSISTANT", false)));
        return members;
    }

    public string ToJson()
    {
        var members = ToTeamMembers().Select(x => new { x.ActorId, x.Role, x.CoreTeam });
        return JsonSerializer.Serialize(members);
    }

    public static ActualTeamModel? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return null;

            string? operatorId = null;
            string? anesthesiologistId = null;
            var nurses = new List<string>();
            var assistants = new List<string>();

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                var actorId = TryGetString(item, "ActorId");
                var role = TryGetString(item, "Role")?.Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(actorId) || string.IsNullOrWhiteSpace(role))
                    continue;

                if (role is "OPERATOR" or "DOKTER" or "SURGEON" && operatorId is null)
                {
                    operatorId = actorId.Trim();
                }
                else if (role is "ANESTHESIOLOGIST" or "ANESTESI" && anesthesiologistId is null)
                {
                    anesthesiologistId = actorId.Trim();
                }
                else if (role is "NURSE" or "PERAWAT")
                {
                    nurses.Add(actorId.Trim());
                }
                else if (role is "ASSISTANT" or "ASISTEN")
                {
                    assistants.Add(actorId.Trim());
                }
            }

            if (string.IsNullOrWhiteSpace(operatorId) ||
                string.IsNullOrWhiteSpace(anesthesiologistId) ||
                nurses.Count == 0)
            {
                return null;
            }

            return new ActualTeamModel(operatorId, anesthesiologistId, nurses, assistants);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ValidateRequiredId(string id, string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new KmoBusinessException("KMO_CORE_TEAM_INCOMPLETE", errorMessage, 422);
        return id.Trim();
    }

    private static string[] NormalizeNurseIds(IEnumerable<string> nurseTeamIds)
    {
        if (nurseTeamIds is null)
            throw new KmoBusinessException(
                "KMO_CORE_TEAM_INCOMPLETE",
                "Minimal satu perawat tim operasi (NurseTeamIds) wajib diisi.",
                422);

        var list = nurseTeamIds.ToList();
        if (list.Count == 0 || list.Any(string.IsNullOrWhiteSpace))
            throw new KmoBusinessException(
                "KMO_CORE_TEAM_INCOMPLETE",
                "Minimal satu perawat tim operasi (NurseTeamIds) wajib diisi.",
                422);

        return list.Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string[] NormalizeAssistantIds(IEnumerable<string>? assistantIds)
    {
        if (assistantIds is null)
            return [];

        var list = assistantIds.ToList();
        if (list.Any(string.IsNullOrWhiteSpace))
            throw new KmoBusinessException(
                "KMO_CORE_TEAM_INCOMPLETE",
                "AssistantId tidak boleh kosong.",
                422);

        return list.Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string? TryGetString(JsonElement element, string propertyName)
    {
        foreach (var prop in element.EnumerateObject())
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
