using System.Data;
using System.Data.SqlClient;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.Shared.User;

public interface IUsmanConsumerDal
{
    Task<string?> GetSecretKeyHashAsync(string consId, CancellationToken cancellationToken = default);
}

public class UsmanConsumerDal : IUsmanConsumerDal
{
    private readonly DatabaseOptions _opt;

    public UsmanConsumerDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public async Task<string?> GetSecretKeyHashAsync(string consId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                SecretKey
            FROM
                USMAN_Consumer
            WHERE
                ConsId = @ConsId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ConsId", consId, SqlDbType.VarChar);

        await using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return await conn.QuerySingleOrDefaultAsync<string?>(
            new CommandDefinition(sql, dp, cancellationToken: cancellationToken));
    }
}
