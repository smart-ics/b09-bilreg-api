using System.Data.SqlClient;
using Bilreg.Application.InventoryContext.ConfigFeature;
using Bilreg.Domain.InventoryContext.ConfigFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.InventoryContext.ConfigFeature;

public record GudangFarConfigDto(
    string ConfigKey,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);

public interface IGudangFarConfigDal
{
    IEnumerable<GudangFarConfigDto> ListByKey(string configKey);
    IEnumerable<LayananGudangOption> ListLayananGudang();
    void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp);
}

public class GudangFarConfigDal : IGudangFarConfigDal
{
    private readonly DatabaseOptions _opt;

    public GudangFarConfigDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<GudangFarConfigDto> ListByKey(string configKey)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<GudangFarConfigDto>("""
            SELECT ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate
            FROM BILRG_GudangFarConfig
            WHERE ConfigKey = @configKey
            ORDER BY ConfigValue
            """, new { configKey });
    }

    public IEnumerable<LayananGudangOption> ListLayananGudang()
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<LayananGudangOption>("""
            SELECT c.ConfigValue AS LayananId,
                   COALESCE(l.fs_nm_layanan, '') AS LayananName
            FROM BILRG_GudangFarConfig c
            INNER JOIN ta_layanan l ON l.fs_kd_layanan = c.ConfigValue
            WHERE c.ConfigKey = @configKey
              AND l.fb_aktif = 1
            ORDER BY l.fs_nm_layanan, c.ConfigValue
            """, new { configKey = GudangFarConfigKeys.LayananGudang });
    }

    public void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        using var tx = conn.BeginTransaction();

        conn.Execute(
            "DELETE FROM BILRG_GudangFarConfig WHERE ConfigKey = @configKey",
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
                INSERT INTO BILRG_GudangFarConfig (
                    ConfigKey, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate)
                VALUES (
                    @ConfigKey, @ConfigValue, @CrtUser, @CrtDate, @UpdUser, @UpdDate)
                """, rows, tx);
        }

        tx.Commit();
    }
}

public class GudangFarConfigRepo : IGudangFarConfigRepo
{
    private readonly IGudangFarConfigDal _dal;

    public GudangFarConfigRepo(IGudangFarConfigDal dal)
    {
        _dal = dal;
    }

    public IReadOnlyList<GudangFarConfigModel> ListByKey(string configKey)
        => _dal.ListByKey(configKey)
            .Select(x => new GudangFarConfigModel(
                x.ConfigKey,
                x.ConfigValue,
                x.CrtUser,
                x.CrtDate,
                x.UpdUser,
                x.UpdDate))
            .ToList();

    public IReadOnlyList<LayananGudangOption> ListLayananGudang()
        => _dal.ListLayananGudang().ToList();

    public void ReplaceByKey(string configKey, IReadOnlyList<string> values, string userId, DateTime timestamp)
        => _dal.ReplaceByKey(configKey, values, userId, timestamp);
}
