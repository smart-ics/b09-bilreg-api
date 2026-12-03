namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public class LabEmrLabelOutboundOptions
{
    public const string SECTION_NAME = "EmrLabelOutbound";

    public bool WorkerEnabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 15;
    public int MaxRetryCount { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
}
