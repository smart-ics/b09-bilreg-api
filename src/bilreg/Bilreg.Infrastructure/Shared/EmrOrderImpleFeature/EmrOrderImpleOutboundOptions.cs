namespace Bilreg.Infrastructure.Shared.EmrOrderImpleFeature;

public class EmrOrderImpleOutboundOptions
{
    public const string SECTION_NAME = "EmrOrderImpleOutbound";

    public bool WorkerEnabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 15;
    public int MaxRetryCount { get; set; } = 10;
    public int BatchSize { get; set; } = 20;
}
