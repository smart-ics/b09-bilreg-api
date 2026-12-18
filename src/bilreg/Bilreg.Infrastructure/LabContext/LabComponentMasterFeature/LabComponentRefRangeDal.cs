using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

public interface ILabComponentRefRangeDal :
    IInsertBulk<LabComponentRefRangeDto>,
    IDelete<ILabComponentMasterKey>,
    IListData<LabComponentRefRangeDto, ILabComponentMasterKey>
{
}

public class LabComponentRefRangeDal : ILabComponentRefRangeDal
{
    private readonly DatabaseOptions _opt;

    public LabComponentRefRangeDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(IEnumerable<LabComponentRefRangeDto> listModel)
    {
        var items = listModel.ToList();
        if (items.Count == 0)
            return;

        const string sql = """
            INSERT INTO BILRG_LabComponentRefRange (
                ComponentId, RuleNo, Gender, AgeUnit, MinAge, MaxAge,
                NormalLow, NormalHigh, CritLow, CritHigh, ReferenceRangeText)
            VALUES (
                @ComponentId, @RuleNo, @Gender, @AgeUnit, @MinAge, @MaxAge,
                @NormalLow, @NormalHigh, @CritLow, @CritHigh, @ReferenceRangeText)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, items);
    }

    public void Delete(ILabComponentMasterKey key)
    {
        const string sql = """
            DELETE FROM BILRG_LabComponentRefRange
            WHERE ComponentId = @ComponentId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public IEnumerable<LabComponentRefRangeDto> ListData(ILabComponentMasterKey key)
    {
        const string sql = """
            SELECT
                ComponentId,
                RuleNo,
                Gender,
                AgeUnit,
                MinAge,
                MaxAge,
                NormalLow,
                NormalHigh,
                CritLow,
                CritHigh,
                ReferenceRangeText
            FROM BILRG_LabComponentRefRange
            WHERE ComponentId = @ComponentId
            ORDER BY RuleNo
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabComponentRefRangeDto>(sql, dp) ?? Enumerable.Empty<LabComponentRefRangeDto>();
    }
}
