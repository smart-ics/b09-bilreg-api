using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.ApotekContext.ConfigFeature;

public record AptConfigDto(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);

public interface IAptConfigDal
{
    IEnumerable<AptConfigDto> ListByKey(string configKey);
    IEnumerable<LayananApotekOption> ListLayananApotek();
    void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp);
}

public class AptConfigDal : IAptConfigDal
{
    private readonly DatabaseOptions _opt;

    public AptConfigDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<AptConfigDto> ListByKey(string configKey)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<AptConfigDto>("""
            SELECT ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate
            FROM BILRG_AptConfig
            WHERE ConfigKey = @configKey
            ORDER BY ConfigValue
            """, new { configKey });
    }

    public IEnumerable<LayananApotekOption> ListLayananApotek()
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<LayananApotekOption>("""
            SELECT c.ConfigValue AS LayananId,
                   COALESCE(l.fs_nm_layanan, '') AS LayananName
            FROM BILRG_AptConfig c
            INNER JOIN ta_layanan l ON l.fs_kd_layanan = c.ConfigValue
            WHERE c.ConfigKey = @configKey
            ORDER BY l.fs_nm_layanan, c.ConfigValue
            """, new { configKey = AptConfigKeys.LayananApotek });
    }

    public void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        using var tx = conn.BeginTransaction();

        conn.Execute(
            "DELETE FROM BILRG_AptConfig WHERE ConfigKey = @configKey",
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
                INSERT INTO BILRG_AptConfig (
                    ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate)
                VALUES (
                    @ConfigKey, @ConfigValue, @CrtUser, @CrtDate, @UpdUser, @UpdDate)
                """, rows, tx);
        }

        tx.Commit();
    }
}

public class AptConfigRepo : IAptConfigRepo
{
    private readonly IAptConfigDal _dal;

    public AptConfigRepo(IAptConfigDal dal)
    {
        _dal = dal;
    }

    public IReadOnlyList<AptConfigModel> ListByKey(string configKey)
        => _dal.ListByKey(configKey)
            .Select(x => new AptConfigModel(
                x.ConfigKey,
                x.ConfigValue,
                x.CrtUser,
                x.CrtDate,
                x.UpdUser,
                x.UpdDate))
            .ToList();

    public IReadOnlyList<LayananApotekOption> ListLayananApotek()
        => _dal.ListLayananApotek().ToList();

    public void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp)
        => _dal.ReplaceByKey(configKey, values, userId, timestamp);
}
