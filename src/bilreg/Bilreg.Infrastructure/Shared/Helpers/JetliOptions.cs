namespace Bilreg.Infrastructure.Shared.Helpers;

public class JetliOptions
{
    public const string SECTION_NAME = "Jetli";
    public string BaseApiUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 10;
}
