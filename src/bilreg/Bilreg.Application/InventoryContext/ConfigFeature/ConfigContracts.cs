namespace Bilreg.Application.InventoryContext.ConfigFeature;

public record LayananGudangOption(string LayananId, string LayananName);

public record GudangFarConfigResponse(string ConfigKey, IReadOnlyList<string> Values);
