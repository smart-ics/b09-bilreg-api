namespace Bilreg.Application.LabContext.ConfigFeature;

public record LabConfigResponse(string ConfigKey, IReadOnlyList<string> Values);
