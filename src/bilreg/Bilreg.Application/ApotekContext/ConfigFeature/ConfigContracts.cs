namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record LayananApotekOption(string LayananId, string LayananName);

public record AptConfigResponse(string ConfigKey, IReadOnlyList<string> Values);

public record AptConfigLocalResponse(string ConfigKey, string WorkstationId, IReadOnlyList<string> Values);
