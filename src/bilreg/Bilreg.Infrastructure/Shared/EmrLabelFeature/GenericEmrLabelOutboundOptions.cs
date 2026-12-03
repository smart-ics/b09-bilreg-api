namespace Bilreg.Infrastructure.Shared.EmrLabelFeature;

public class GenericEmrLabelOutboundOptions
{
    public const string SECTION_NAME = "GenericEmrLabelOutbound";

    public bool WorkerEnabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 15;
    public int MaxRetryCount { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}
