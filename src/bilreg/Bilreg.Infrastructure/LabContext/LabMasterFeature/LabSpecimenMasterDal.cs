using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabMasterFeature;

public class LabSpecimenMasterDal : ILabSpecimenMasterDal
{
    private const string SelectColumns = """
        SpecimenId,
        SpecimenCode,
        SpecimenName,
        SnomedCode,
        IsActive,
        CrtUser,
        CrtDate,
        UpdUser,
        UpdDate,
        VodUser,
        VodDate
        """;

    private readonly DatabaseOptions _opt;

    public LabSpecimenMasterDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(LabSpecimenMasterDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_LabSpecimenMaster (
                SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
            VALUES (
                @SpecimenId, @SpecimenCode, @SpecimenName, @SnomedCode, @IsActive,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(LabSpecimenMasterDto dto)
    {
        const string sql = """
            UPDATE BILRG_LabSpecimenMaster
            SET SpecimenCode = @SpecimenCode,
                SpecimenName = @SpecimenName,
                SnomedCode = @SnomedCode,
                IsActive = @IsActive,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate,
                VodUser = @VodUser,
                VodDate = @VodDate
            WHERE SpecimenId = @SpecimenId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(ILabSpecimenKey key)
    {
        const string sql = """
            DELETE FROM BILRG_LabSpecimenMaster
            WHERE SpecimenId = @SpecimenId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@SpecimenId", key.SpecimenId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public bool IsUsed(ILabSpecimenKey key)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM BILRG_LabTestDefinition WHERE SpecimenId = @SpecimenId
                UNION ALL
                SELECT 1 FROM BILRG_LabOrderItem WHERE SpecimenId = @SpecimenId
            ) THEN 1 ELSE 0 END
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@SpecimenId", key.SpecimenId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ExecuteScalar<int>(sql, dp) == 1;
    }

    public LabSpecimenMasterDto? GetData(ILabSpecimenKey key)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabSpecimenMaster
            WHERE SpecimenId = @SpecimenId
              AND VodUser = ''
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@SpecimenId", key.SpecimenId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<LabSpecimenMasterDto>(sql, dp);
    }

    public IEnumerable<LabSpecimenMasterDto> ListData()
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabSpecimenMaster
            WHERE VodUser = ''
            ORDER BY SpecimenName
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabSpecimenMasterDto>(sql) ?? Enumerable.Empty<LabSpecimenMasterDto>();
    }

    public IEnumerable<LabSpecimenMasterDto> ListData(string? search, bool? isActive = null)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabSpecimenMaster
            WHERE VodUser = ''
              AND (@IsActive IS NULL OR IsActive = @IsActive)
              AND (
                  @Search IS NULL OR @Search = ''
                  OR SpecimenId LIKE @SearchPattern
                  OR SpecimenCode LIKE @SearchPattern
                  OR SpecimenName LIKE @SearchPattern
                  OR SnomedCode LIKE @SearchPattern
              )
            ORDER BY SpecimenName
            """;

        var searchPattern = string.IsNullOrWhiteSpace(search)
            ? null
            : $"%{search.Trim()}%";

        var dp = new DynamicParameters();
        dp.Add("@IsActive", isActive, DbType.Boolean);
        dp.AddParam("@Search", search ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SearchPattern", searchPattern ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabSpecimenMasterDto>(sql, dp) ?? Enumerable.Empty<LabSpecimenMasterDto>();
    }

    private static DynamicParameters BuildParams(LabSpecimenMasterDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@SpecimenId", dto.SpecimenId, SqlDbType.VarChar);
        dp.AddParam("@SpecimenCode", dto.SpecimenCode, SqlDbType.VarChar);
        dp.AddParam("@SpecimenName", dto.SpecimenName, SqlDbType.VarChar);
        dp.AddParam("@SnomedCode", dto.SnomedCode, SqlDbType.VarChar);
        dp.Add("@IsActive", dto.IsActive, DbType.Boolean);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.AddParam("@UpdDate", dto.UpdDate, SqlDbType.DateTime);
        dp.AddParam("@VodUser", dto.VodUser, SqlDbType.VarChar);
        dp.AddParam("@VodDate", dto.VodDate, SqlDbType.DateTime);
        return dp;
    }
}
