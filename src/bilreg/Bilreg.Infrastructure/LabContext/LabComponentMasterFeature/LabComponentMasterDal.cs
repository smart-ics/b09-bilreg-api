using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

public interface ILabComponentMasterDal :
    IInsert<LabComponentMasterDto>,
    IUpdate<LabComponentMasterDto>,
    IDelete<ILabComponentMasterKey>,
    IGetData<LabComponentMasterDto, ILabComponentMasterKey>,
    IListData<LabComponentMasterDto>,
    IListData<LabComponentMasterDto, LabComponentMasterListFilter>
{
    LabComponentMasterDto? GetByComponentCode(string componentCode);
    string? GetMaxComponentId();
    bool IsUsed(ILabComponentMasterKey key);
}

public class LabComponentMasterDal : ILabComponentMasterDal
{
    private const string SelectColumns = """
        ComponentId,
        LoincCode,
        ComponentCode,
        ComponentName,
        ComponentNameIndonesia,
        ResultType,
        DefaultUnit,
        IsSystem,
        IsActive,
        CrtUser,
        CrtDate,
        UpdUser,
        UpdDate,
        VodUser,
        VodDate,
        LoincScale
        """;

    private readonly DatabaseOptions _opt;

    public LabComponentMasterDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(LabComponentMasterDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_LabComponentMaster (
                ComponentId, LoincCode, LoincScale, ComponentCode, ComponentName, ComponentNameIndonesia,
                ResultType, DefaultUnit, IsSystem, IsActive,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
            VALUES (
                @ComponentId, @LoincCode, @LoincScale, @ComponentCode, @ComponentName, @ComponentNameIndonesia,
                @ResultType, @DefaultUnit, @IsSystem, @IsActive,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(LabComponentMasterDto dto)
    {
        const string sql = """
            UPDATE BILRG_LabComponentMaster
            SET LoincCode = @LoincCode,
                LoincScale = @LoincScale,
                ComponentCode = @ComponentCode,
                ComponentName = @ComponentName,
                ComponentNameIndonesia = @ComponentNameIndonesia,
                ResultType = @ResultType,
                DefaultUnit = @DefaultUnit,
                IsSystem = @IsSystem,
                IsActive = @IsActive,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate,
                VodUser = @VodUser,
                VodDate = @VodDate
            WHERE ComponentId = @ComponentId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(ILabComponentMasterKey key)
    {
        const string sql = """
            DELETE FROM BILRG_LabComponentMaster
            WHERE ComponentId = @ComponentId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public bool IsUsed(ILabComponentMasterKey key)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM BILRG_LabTestComponent WHERE ComponentId = @ComponentId
                UNION ALL
                SELECT 1 FROM BILRG_LabOrderItemComponent WHERE ComponentId = @ComponentId
                UNION ALL
                SELECT 1 FROM BILRG_LabResultItem WHERE ComponentId = @ComponentId
            ) THEN 1 ELSE 0 END
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ExecuteScalar<int>(sql, dp) == 1;
    }

    public LabComponentMasterDto GetData(ILabComponentMasterKey key)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabComponentMaster
            WHERE ComponentId = @ComponentId
              AND VodUser = ''
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", key.ComponentId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ReadSingle<LabComponentMasterDto>(sql, dp);
    }

    public LabComponentMasterDto? GetByComponentCode(string componentCode)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabComponentMaster
            WHERE ComponentCode = @ComponentCode
              AND VodUser = ''
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ComponentCode", componentCode, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<LabComponentMasterDto>(sql, dp);
    }

    public string? GetMaxComponentId()
    {
        const string sql = """
            SELECT MAX(ComponentId) AS MaxId
            FROM BILRG_LabComponentMaster
            WHERE LEFT(ComponentId, 3) = 'MLC'
              AND LEN(ComponentId) = 7
              AND VodUser = ''
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<string?>(sql);
    }

    public IEnumerable<LabComponentMasterDto> ListData()
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabComponentMaster
            WHERE VodUser = ''
            ORDER BY ComponentCode
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabComponentMasterDto>(sql) ?? Enumerable.Empty<LabComponentMasterDto>();
    }

    public IEnumerable<LabComponentMasterDto> ListData(LabComponentMasterListFilter filter)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabComponentMaster
            WHERE VodUser = ''
              AND (@ActiveOnly = 0 OR IsActive = 1)
              AND (
                  @Search IS NULL
                  OR @Search = ''
                  OR ComponentCode LIKE @SearchPattern
                  OR ComponentName LIKE @SearchPattern
              )
            ORDER BY ComponentCode
            """;

        var searchPattern = string.IsNullOrWhiteSpace(filter.Search)
            ? null
            : $"%{filter.Search.Trim()}%";

        var dp = new DynamicParameters();
        dp.AddParam("@ActiveOnly", filter.ActiveOnly ? 1 : 0, SqlDbType.Bit);
        dp.AddParam("@Search", filter.Search ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SearchPattern", searchPattern ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabComponentMasterDto>(sql, dp) ?? Enumerable.Empty<LabComponentMasterDto>();
    }

    private static DynamicParameters BuildParams(LabComponentMasterDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@ComponentId", dto.ComponentId, SqlDbType.VarChar);
        dp.Add("@LoincCode", dto.LoincCode, DbType.String);
        dp.Add("@LoincScale", dto.LoincScale, DbType.String);
        dp.AddParam("@ComponentCode", dto.ComponentCode, SqlDbType.VarChar);
        dp.AddParam("@ComponentName", dto.ComponentName, SqlDbType.VarChar);
        dp.Add("@ComponentNameIndonesia", dto.ComponentNameIndonesia, DbType.String);
        dp.AddParam("@ResultType", dto.ResultType, SqlDbType.Int);
        dp.AddParam("@DefaultUnit", dto.DefaultUnit, SqlDbType.VarChar);
        dp.AddParam("@IsSystem", dto.IsSystem, SqlDbType.Bit);
        dp.AddParam("@IsActive", dto.IsActive, SqlDbType.Bit);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.AddParam("@UpdDate", dto.UpdDate, SqlDbType.DateTime);
        dp.AddParam("@VodUser", dto.VodUser, SqlDbType.VarChar);
        dp.AddParam("@VodDate", dto.VodDate, SqlDbType.DateTime);
        return dp;
    }
}
