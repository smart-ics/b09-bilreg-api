using Bilreg.Infrastructure.ChargeContext.TindakanFeature;
using FluentAssertions;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class SqlOrderTdkExecutionLockTest
{
    private sealed class FakeSqlAppLockSession : SqlOrderTdkExecutionLock.ISqlAppLockSession
    {
        public Func<string, int, CancellationToken, Task<int>> OnAcquire { get; init; }
            = (_, _, _) => Task.FromResult(0);

        public Func<string, Task> OnRelease { get; init; }
            = _ => Task.CompletedTask;

        public int AcquireCallCount { get; private set; }
        public string? LastAcquireResource { get; private set; }
        public int LastAcquireTimeoutMs { get; private set; }
        public int ReleaseCallCount { get; private set; }
        public string? LastReleaseResource { get; private set; }
        public int DisposeCallCount { get; private set; }

        public Task<int> AcquireAsync(string resource, int timeoutMs, CancellationToken ct)
        {
            AcquireCallCount++;
            LastAcquireResource = resource;
            LastAcquireTimeoutMs = timeoutMs;
            return OnAcquire(resource, timeoutMs, ct);
        }

        public Task ReleaseAsync(string resource)
        {
            ReleaseCallCount++;
            LastReleaseResource = resource;
            return OnRelease(resource);
        }

        public ValueTask DisposeAsync()
        {
            DisposeCallCount++;
            return ValueTask.CompletedTask;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TryAcquireAsync_GivenBlankChartOrderId_ThrowsArgumentException(string chartOrderId)
    {
        var session = new FakeSqlAppLockSession();
        var sut = new SqlOrderTdkExecutionLock(() => session);

        var act = async () => await sut.TryAcquireAsync(chartOrderId);

        await act.Should().ThrowAsync<ArgumentException>();
        session.AcquireCallCount.Should().Be(0);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenLockAcquired_ReleasesAndDisposesOnDisposeAsync()
    {
        var session = new FakeSqlAppLockSession { OnAcquire = (_, _, _) => Task.FromResult(0) };
        var sut = new SqlOrderTdkExecutionLock(() => session);

        var handle = await sut.TryAcquireAsync(" ORD-01 ", TimeSpan.FromSeconds(5));

        handle.Should().NotBeNull();
        session.LastAcquireResource.Should().Be("BILRG:OrderTdkExec:ORD-01");
        session.LastAcquireTimeoutMs.Should().Be(5000);
        session.ReleaseCallCount.Should().Be(0);
        session.DisposeCallCount.Should().Be(0);

        await handle!.DisposeAsync();

        session.ReleaseCallCount.Should().Be(1);
        session.LastReleaseResource.Should().Be("BILRG:OrderTdkExec:ORD-01");
        session.DisposeCallCount.Should().Be(1);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenHandleDisposedMultipleTimes_ReleasesAndDisposesOnlyOnce()
    {
        var session = new FakeSqlAppLockSession { OnAcquire = (_, _, _) => Task.FromResult(1) };
        var sut = new SqlOrderTdkExecutionLock(() => session);

        var handle = await sut.TryAcquireAsync("ORD-02");
        await handle!.DisposeAsync();
        await handle.DisposeAsync();

        session.ReleaseCallCount.Should().Be(1);
        session.DisposeCallCount.Should().Be(1);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenLockTimesOut_ReturnsNullAndDisposesSession()
    {
        var session = new FakeSqlAppLockSession { OnAcquire = (_, _, _) => Task.FromResult(-1) };
        var sut = new SqlOrderTdkExecutionLock(() => session);

        var handle = await sut.TryAcquireAsync("ORD-03");

        handle.Should().BeNull();
        session.ReleaseCallCount.Should().Be(0);
        session.DisposeCallCount.Should().Be(1);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenLockReturnsUnexpectedErrorCode_ThrowsAndDisposesSession()
    {
        var session = new FakeSqlAppLockSession { OnAcquire = (_, _, _) => Task.FromResult(-3) };
        var sut = new SqlOrderTdkExecutionLock(() => session);

        var act = async () => await sut.TryAcquireAsync("ORD-04");

        await act.Should().ThrowAsync<InvalidOperationException>();
        session.ReleaseCallCount.Should().Be(0);
        session.DisposeCallCount.Should().Be(1);
    }

    [Fact]
    public async Task TryAcquireAsync_WhenReleaseThrowsOnDispose_StillDisposesSession()
    {
        var session = new FakeSqlAppLockSession
        {
            OnAcquire = (_, _, _) => Task.FromResult(0),
            OnRelease = _ => throw new InvalidOperationException("Connection dropped")
        };
        var sut = new SqlOrderTdkExecutionLock(() => session);
        var handle = await sut.TryAcquireAsync("ORD-05");

        await handle!.DisposeAsync();

        session.ReleaseCallCount.Should().Be(1);
        session.DisposeCallCount.Should().Be(1);
    }

    [Fact]
    public void NormalizeTimeoutMs_BoundsTimeoutBetweenZeroAndMax()
    {
        SqlOrderTdkExecutionLock.NormalizeTimeoutMs(null)
            .Should().Be(SqlOrderTdkExecutionLock.DefaultTimeoutSeconds * 1000);
        SqlOrderTdkExecutionLock.NormalizeTimeoutMs(TimeSpan.FromSeconds(-5))
            .Should().Be(0);
        SqlOrderTdkExecutionLock.NormalizeTimeoutMs(TimeSpan.FromMinutes(5))
            .Should().Be(SqlOrderTdkExecutionLock.MaxTimeoutSeconds * 1000);
        SqlOrderTdkExecutionLock.NormalizeTimeoutMs(TimeSpan.FromSeconds(7))
            .Should().Be(7000);
    }
}
