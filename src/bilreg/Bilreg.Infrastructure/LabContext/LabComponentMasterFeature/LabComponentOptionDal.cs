using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

public interface ILabComponentOptionDal :
    IInsertBulk<LabComponentOptionDto>,
    IDelete<ILabComponentMasterKey>,
    IListData<LabComponentOptionDto, ILabComponentMasterKey>
{
}

public class LabComponentOptionDal : ILabComponentOptionDal
{
    private readonly DatabaseOptions _opt;

    public LabComponentOptionDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(IEnumerable<LabComponentOptionDto> listModel)
    {
        var items = listModel.ToList();
        if (items.Count == 0)
            return;

        const string sql = """
            INSERT INTO BILRG_LabComponentOption (
                ComponentId, SequenceNo, OptionValue, OptionLabel,
                TerminologyCode, TerminologySystem, IsActive)
            VALUES (
                @ComponentId, @SequenceNo, @OptionValue, @OptionLabel,
                @TerminologyCode, @TerminologySystem, @IsActive)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, items);
    }

    public void Delete(ILabComponentMasterKey key)
    {
        const string sql = """
            DELETE FROM BILRG_LabComponentOption
            WHERE ComponentId = @ComponentId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public IEnumerable<LabComponentOptionDto> ListData(ILabComponentMasterKey key)
    {
        const string sql = """
            SELECT
                ComponentId,
                SequenceNo,
                OptionValue,
                OptionLabel,
                TerminologyCode,
                TerminologySystem,
                IsActive
            FROM BILRG_LabComponentOption
            WHERE ComponentId = @ComponentId
            ORDER BY SequenceNo
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabComponentOptionDto>(sql, dp) ?? Enumerable.Empty<LabComponentOptionDto>();
    }
}
