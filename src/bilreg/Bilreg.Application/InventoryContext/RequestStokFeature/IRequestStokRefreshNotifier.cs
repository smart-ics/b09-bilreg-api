namespace Bilreg.Application.InventoryContext.RequestStokFeature;

/// <summary>
/// Port abstraksi untuk mengirim hint refresh realtime RequestStok ke klien SignalR.
/// </summary>
public interface IRequestStokRefreshNotifier
{
    Task NotifyRefreshAsync(string layananId, string reason, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementasi no-op untuk pengujian unit atau konteks tanpa SignalR.
/// </summary>
public sealed class NullRequestStokRefreshNotifier : IRequestStokRefreshNotifier
{
    public Task NotifyRefreshAsync(string layananId, string reason, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
