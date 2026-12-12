using System.Data.SqlClient;
using Bilreg.Application.LabContext.ConfigFeature;
using Bilreg.Domain.LabContext.ConfigFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.LabContext.ConfigFeature;

public record LabConfigDto(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);

public interface ILabConfigDal
{
    IEnumerable<LabConfigDto> ListByKey(string configKey);
    void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp);
}

public class LabConfigDal : ILabConfigDal
{
    private readonly DatabaseOptions _opt;

    public LabConfigDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<LabConfigDto> ListByKey(string configKey)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<LabConfigDto>("""
            SELECT ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate
            FROM BILRG_LabConfig
            WHERE ConfigKey = @configKey
            ORDER BY ConfigValue
            """, new { configKey });
    }

    public void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        using var tx = conn.BeginTransaction();

        conn.Execute(
            "DELETE FROM BILRG_LabConfig WHERE ConfigKey = @configKey",
            new { configKey },
            tx);

        if (values.Count > 0)
        {
            var rows = values.Select(value => new
            {
                ConfigKey = configKey,
                ConfigValue = value,
                CrtUser = userId,
                CrtDate = timestamp,
                UpdUser = userId,
                UpdDate = timestamp
            });

            conn.Execute("""
                INSERT INTO BILRG_LabConfig (
                    ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate)
                VALUES (
                    @ConfigKey, @ConfigValue, @CrtUser, @CrtDate, @UpdUser, @UpdDate)
                """, rows, tx);
        }

        tx.Commit();
    }
}

public class LabConfigRepo : ILabConfigRepo
{
    private readonly ILabConfigDal _dal;

    public LabConfigRepo(ILabConfigDal dal)
    {
        _dal = dal;
    }

    public IReadOnlyList<LabConfigModel> ListByKey(string configKey)
        => _dal.ListByKey(configKey)
            .Select(x => new LabConfigModel(
                x.ConfigKey,
                x.ConfigValue,
                x.CrtUser,
                x.CrtDate,
                x.UpdUser,
                x.UpdDate))
            .ToList();

    public void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp)
        => _dal.ReplaceByKey(configKey, values, userId, timestamp);
}
