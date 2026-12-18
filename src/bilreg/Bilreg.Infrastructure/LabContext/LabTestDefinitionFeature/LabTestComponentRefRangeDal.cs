using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabTestDefinitionFeature;

public interface ILabTestComponentRefRangeDal :
    IInsertBulk<LabTestComponentRefRangeDto>,
    IDelete<ILabTestDefinitionKey>,
    IListData<LabTestComponentRefRangeDto, ILabTestDefinitionKey>
{
}

public class LabTestComponentRefRangeDal : ILabTestComponentRefRangeDal
{
    private readonly DatabaseOptions _opt;

    public LabTestComponentRefRangeDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(IEnumerable<LabTestComponentRefRangeDto> listModel)
    {
        var items = listModel.ToList();
        if (items.Count == 0)
            return;

        const string sql = """
            INSERT INTO BILRG_LabTestComponentRefRange (
                TestDefinitionId, SequenceNo, RuleNo, Gender, AgeUnit, MinAge, MaxAge,
                NormalLow, NormalHigh, CritLow, CritHigh, ReferenceRangeText)
            VALUES (
                @TestDefinitionId, @SequenceNo, @RuleNo, @Gender, @AgeUnit, @MinAge, @MaxAge,
                @NormalLow, @NormalHigh, @CritLow, @CritHigh, @ReferenceRangeText)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, items);
    }

    public void Delete(ILabTestDefinitionKey key)
    {
        const string sql = """
            DELETE FROM BILRG_LabTestComponentRefRange
            WHERE TestDefinitionId = @TestDefinitionId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TestDefinitionId", key.TestDefinitionId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public IEnumerable<LabTestComponentRefRangeDto> ListData(ILabTestDefinitionKey filter)
    {
        const string sql = """
            SELECT
                TestDefinitionId,
                SequenceNo,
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
            FROM BILRG_LabTestComponentRefRange
            WHERE TestDefinitionId = @TestDefinitionId
            ORDER BY SequenceNo, RuleNo
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TestDefinitionId", filter.TestDefinitionId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabTestComponentRefRangeDto>(sql, dp) ?? Enumerable.Empty<LabTestComponentRefRangeDto>();
    }
}
