namespace Bilreg.Application.ChargeContext.TindakanFeature;

public interface IOrderTdkExecutionLock
{
    Task<IAsyncDisposable?> TryAcquireAsync(
        string chartOrderId,
        TimeSpan? timeout = null,
        CancellationToken ct = default);
}

public sealed class NullOrderTdkExecutionLock : IOrderTdkExecutionLock
{
    private static readonly IAsyncDisposable NoOpHandle = new NoOpAsyncDisposable();

    public Task<IAsyncDisposable?> TryAcquireAsync(
        string chartOrderId,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
        => Task.FromResult<IAsyncDisposable?>(NoOpHandle);

    private sealed class NoOpAsyncDisposable : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
