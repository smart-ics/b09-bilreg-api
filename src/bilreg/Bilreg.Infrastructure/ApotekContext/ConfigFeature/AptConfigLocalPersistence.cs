using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.ConfigFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.ApotekContext.ConfigFeature;

public record AptConfigLocalDto(
    string ConfigKey,
    string WorkstationId,
    string ConfigValue,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate);

public interface IAptConfigLocalDal
{
    IEnumerable<AptConfigLocalDto> ListByKeyWorkstation(string configKey, string workstationId);
    void ReplaceByKeyWorkstation(string configKey, string workstationId, IReadOnlyList<string> values, string userId, DateTime timestamp);
}

public class AptConfigLocalDal : IAptConfigLocalDal
{
    private readonly DatabaseOptions _opt;

    public AptConfigLocalDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<AptConfigLocalDto> ListByKeyWorkstation(string configKey, string workstationId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<AptConfigLocalDto>("""
            SELECT ConfigKey, WorkstationId, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate
            FROM BILRG_AptConfigLocal
            WHERE ConfigKey = @configKey
              AND WorkstationId = @workstationId
            ORDER BY ConfigValue
            """, new { configKey, workstationId });
    }

    public void ReplaceByKeyWorkstation(string configKey, string workstationId, IReadOnlyList<string> values, string userId, DateTime timestamp)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        using var tx = conn.BeginTransaction();

        conn.Execute(
            "DELETE FROM BILRG_AptConfigLocal WHERE ConfigKey = @configKey AND WorkstationId = @workstationId",
            new { configKey, workstationId },
            tx);

        if (values.Count > 0)
        {
            var rows = values.Select(value => new
            {
                ConfigKey = configKey,
                WorkstationId = workstationId,
                ConfigValue = value,
                CrtUser = userId,
                CrtDate = timestamp,
                UpdUser = userId,
                UpdDate = timestamp
            });

            conn.Execute("""
                INSERT INTO BILRG_AptConfigLocal (
                    ConfigKey, WorkstationId, ConfigValue, CrtUser, CrtDate, UpdUser, UpdDate)
                VALUES (
                    @ConfigKey, @WorkstationId, @ConfigValue, @CrtUser, @CrtDate, @UpdUser, @UpdDate)
                """, rows, tx);
        }

        tx.Commit();
    }
}

public class AptConfigLocalRepo : IAptConfigLocalRepo
{
    private readonly IAptConfigLocalDal _dal;

    public AptConfigLocalRepo(IAptConfigLocalDal dal)
    {
        _dal = dal;
    }

    public IReadOnlyList<AptConfigLocalModel> ListByKeyWorkstation(string configKey, string workstationId)
        => _dal.ListByKeyWorkstation(configKey, workstationId)
            .Select(x => new AptConfigLocalModel(
                x.ConfigKey,
                x.WorkstationId,
                x.ConfigValue,
                x.CrtUser,
                x.CrtDate,
                x.UpdUser,
                x.UpdDate))
            .ToList();

    public void ReplaceByKeyWorkstation(string configKey, string workstationId, IReadOnlyList<string> values, string userId, DateTime timestamp)
        => _dal.ReplaceByKeyWorkstation(configKey, workstationId, values, userId, timestamp);
}
