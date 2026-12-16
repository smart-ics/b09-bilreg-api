namespace Bilreg.Application.ChargeContext.TindakanFeature;

public record TindakanTimelineRefreshHint(string RegId, string LayananId, string Reason);

public interface ITindakanTimelineRefreshPublisher
{
    Task PublishRefreshHint(string regId, string layananId, string reason, CancellationToken cancellationToken = default);
}

public sealed class NullTindakanTimelineRefreshPublisher : ITindakanTimelineRefreshPublisher
{
    public Task PublishRefreshHint(string regId, string layananId, string reason, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
