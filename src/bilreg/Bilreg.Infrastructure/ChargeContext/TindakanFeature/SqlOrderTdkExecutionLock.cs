using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.ChargeContext.TindakanFeature;

public class SqlOrderTdkExecutionLock : IOrderTdkExecutionLock
{
    public const int DefaultTimeoutSeconds = 10;
    public const int MaxTimeoutSeconds = 30;
    private const int SqlAppLockTimeoutResult = -1;

    private readonly Func<ISqlAppLockSession> _sessionFactory;

    public SqlOrderTdkExecutionLock(IOptions<DatabaseOptions> opt)
        : this(() => new SqlAppLockSession(ConnStringHelper.Get(opt.Value)))
    {
    }

    internal SqlOrderTdkExecutionLock(Func<ISqlAppLockSession> sessionFactory)
    {
        _sessionFactory = sessionFactory ?? throw new ArgumentNullException(nameof(sessionFactory));
    }

    public async Task<IAsyncDisposable?> TryAcquireAsync(
        string chartOrderId,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chartOrderId);

        var resource = BuildResourceName(chartOrderId);
        var timeoutMs = NormalizeTimeoutMs(timeout);
        var session = _sessionFactory();

        try
        {
            var lockResult = await session.AcquireAsync(resource, timeoutMs, ct);
            if (lockResult >= 0)
                return new LockHandle(session, resource);

            if (lockResult == SqlAppLockTimeoutResult)
            {
                await session.DisposeAsync();
                return null;
            }

            throw new InvalidOperationException(
                $"Failed to acquire application lock '{resource}' (sp_getapplock result: {lockResult}).");
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }

    internal static string BuildResourceName(string chartOrderId)
    {
        var trimmed = chartOrderId.Trim();
        var resource = $"BILRG:OrderTdkExec:{trimmed}";
        return resource.Length <= 255 ? resource : resource[..255];
    }

    internal static int NormalizeTimeoutMs(TimeSpan? timeout)
    {
        var effective = timeout ?? TimeSpan.FromSeconds(DefaultTimeoutSeconds);
        if (effective <= TimeSpan.Zero)
            return 0;

        var maxMs = MaxTimeoutSeconds * 1000;
        var totalMs = effective.TotalMilliseconds;
        return totalMs >= maxMs ? maxMs : (int)totalMs;
    }

    internal interface ISqlAppLockSession : IAsyncDisposable
    {
        Task<int> AcquireAsync(string resource, int timeoutMs, CancellationToken ct);
        Task ReleaseAsync(string resource);
    }

    private sealed class LockHandle : IAsyncDisposable
    {
        private readonly ISqlAppLockSession _session;
        private readonly string _resource;
        private int _disposed;

        public LockHandle(ISqlAppLockSession session, string resource)
        {
            _session = session;
            _resource = resource;
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            try
            {
                await _session.ReleaseAsync(_resource);
            }
            catch
            {
                // Connection may already be closed or broken; DisposeAsync still runs in finally.
            }
            finally
            {
                await _session.DisposeAsync();
            }
        }
    }

    private sealed class SqlAppLockSession : ISqlAppLockSession
    {
        private readonly SqlConnection _conn;

        public SqlAppLockSession(string connectionString)
        {
            _conn = new SqlConnection(connectionString);
        }

        public async Task<int> AcquireAsync(string resource, int timeoutMs, CancellationToken ct)
        {
            await _conn.OpenAsync(ct);

            const string sql = """
                DECLARE @LockResult INT;
                EXEC @LockResult = sys.sp_getapplock
                    @Resource = @Resource,
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Session',
                    @LockTimeout = @LockTimeoutMs;
                SET @Result = @LockResult;
                """;

            var dp = new DynamicParameters();
            dp.Add("@Resource", resource, DbType.String, size: 255);
            dp.Add("@LockTimeoutMs", timeoutMs, DbType.Int32);
            dp.Add("@Result", dbType: DbType.Int32, direction: ParameterDirection.Output);

            await _conn.ExecuteAsync(new CommandDefinition(sql, dp, cancellationToken: ct));
            return dp.Get<int>("@Result");
        }

        public async Task ReleaseAsync(string resource)
        {
            if (_conn.State != ConnectionState.Open)
                return;

            const string sql = """
                EXEC sys.sp_releaseapplock
                    @Resource = @Resource,
                    @LockOwner = 'Session';
                """;

            var dp = new DynamicParameters();
            dp.Add("@Resource", resource, DbType.String, size: 255);

            await _conn.ExecuteAsync(new CommandDefinition(sql, dp, cancellationToken: CancellationToken.None));
        }

        public async ValueTask DisposeAsync()
        {
            await _conn.CloseAsync();
            await _conn.DisposeAsync();
        }
    }
}
