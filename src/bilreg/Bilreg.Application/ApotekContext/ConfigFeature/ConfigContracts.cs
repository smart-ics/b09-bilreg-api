namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record LayananApotekOption(string LayananId, string LayananName);

public record AptConfigResponse(string ConfigKey, IReadOnlyList<string> Values);
