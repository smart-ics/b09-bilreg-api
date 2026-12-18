using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.LabContext.LabTestDefinitionFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.LabContext.LabTestDefinitionFeature;

public interface ILabTestDefinitionDal :
    IInsert<LabTestDefinitionDto>,
    IUpdate<LabTestDefinitionDto>,
    IDelete<ILabTestDefinitionKey>,
    IGetData<LabTestDefinitionDto?, ILabTestDefinitionKey>,
    IListData<LabTestDefinitionDto>,
    IListData<LabTestDefinitionDto, LabTestDefinitionListFilter>
{
    string? GetMaxTestDefinitionId();
    LabTestDefinitionDto? GetActiveByTarifId(string tarifId, string? excludeTestDefinitionId);
    IEnumerable<LabTestDefinitionViewDto> ListProjected(LabTestDefinitionListFilter filter);
    bool IsUsed(ILabTestDefinitionKey key);
}

public class LabTestDefinitionDal : ILabTestDefinitionDal
{
    private const string SelectColumns = """
        TestDefinitionId,
        TarifId,
        TarifCode,
        TarifName,
        LabTestCode,
        LabTestName,
        SpecimenType,
        VacutainerType,
        IsActive,
        CrtUser,
        CrtDate,
        UpdUser,
        UpdDate,
        VodUser,
        VodDate,
        ServiceType,
        DisciplineId,
        TestGroupId,
        SpecimenId,
        SnomedSpecimenCode
        """;

    private readonly DatabaseOptions _opt;

    public LabTestDefinitionDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(LabTestDefinitionDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_LabTestDefinition (
                TestDefinitionId, TarifId, TarifCode, TarifName,
                LabTestCode, LabTestName, SpecimenType, VacutainerType, IsActive,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate,
                ServiceType, DisciplineId, TestGroupId, SpecimenId, SnomedSpecimenCode)
            VALUES (
                @TestDefinitionId, @TarifId, @TarifCode, @TarifName,
                @LabTestCode, @LabTestName, @SpecimenType, @VacutainerType, @IsActive,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate,
                @ServiceType, @DisciplineId, @TestGroupId, @SpecimenId, @SnomedSpecimenCode)
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(LabTestDefinitionDto dto)
    {
        const string sql = """
            UPDATE BILRG_LabTestDefinition
            SET TarifId = @TarifId,
                TarifCode = @TarifCode,
                TarifName = @TarifName,
                LabTestCode = @LabTestCode,
                LabTestName = @LabTestName,
                SpecimenType = @SpecimenType,
                VacutainerType = @VacutainerType,
                IsActive = @IsActive,
                CrtUser = @CrtUser, CrtDate = @CrtDate,
                UpdUser = @UpdUser, UpdDate = @UpdDate,
                VodUser = @VodUser, VodDate = @VodDate,
                ServiceType = @ServiceType,
                DisciplineId = @DisciplineId,
                TestGroupId = @TestGroupId,
                SpecimenId = @SpecimenId,
                SnomedSpecimenCode = @SnomedSpecimenCode
            WHERE TestDefinitionId = @TestDefinitionId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(ILabTestDefinitionKey key)
    {
        const string sql = """
            DELETE FROM BILRG_LabTestDefinition
            WHERE TestDefinitionId = @TestDefinitionId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TestDefinitionId", key.TestDefinitionId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public bool IsUsed(ILabTestDefinitionKey key)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM BILRG_LabOrderItem WHERE TestDefinitionId = @TestDefinitionId
            ) THEN 1 ELSE 0 END
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TestDefinitionId", key.TestDefinitionId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ExecuteScalar<int>(sql, dp) == 1;
    }

    public LabTestDefinitionDto? GetData(ILabTestDefinitionKey key)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabTestDefinition
            WHERE TestDefinitionId = @TestDefinitionId
              AND VodUser = ''
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TestDefinitionId", key.TestDefinitionId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<LabTestDefinitionDto>(sql, dp);
    }

    public IEnumerable<LabTestDefinitionDto> ListData()
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabTestDefinition
            WHERE VodUser = ''
            ORDER BY LabTestCode
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabTestDefinitionDto>(sql) ?? Enumerable.Empty<LabTestDefinitionDto>();
    }

    public IEnumerable<LabTestDefinitionDto> ListData(LabTestDefinitionListFilter filter)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabTestDefinition
            WHERE VodUser = ''
              AND (@ActiveOnly = 0 OR IsActive = 1)
              AND (
                  @TarifId IS NULL OR @TarifId = '' OR TarifId = @TarifId
              )
              AND (
                  @Search IS NULL OR @Search = ''
                  OR LabTestCode LIKE @SearchPattern
                  OR LabTestName LIKE @SearchPattern
                  OR TarifCode LIKE @SearchPattern
                  OR TarifId LIKE @SearchPattern
                  OR TarifName LIKE @SearchPattern
                  OR SpecimenType LIKE @SearchPattern
              )
            ORDER BY LabTestCode
            """;

        var searchPattern = string.IsNullOrWhiteSpace(filter.Search)
            ? null
            : $"%{filter.Search.Trim()}%";

        var dp = new DynamicParameters();
        dp.AddParam("@ActiveOnly", filter.ActiveOnly ? 1 : 0, SqlDbType.Bit);
        dp.AddParam("@TarifId", filter.TarifId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Search", filter.Search ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SearchPattern", searchPattern ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabTestDefinitionDto>(sql, dp) ?? Enumerable.Empty<LabTestDefinitionDto>();
    }

    public IEnumerable<LabTestDefinitionViewDto> ListProjected(LabTestDefinitionListFilter filter)
    {
        const string sql = """
            SELECT 
                d.TestDefinitionId,
                d.TarifId,
                d.TarifCode,
                d.TarifName,
                d.LabTestCode,
                d.LabTestName,
                d.SpecimenType,
                d.VacutainerType,
                d.IsActive,
                ISNULL(c.ComponentCount, 0) AS ComponentCount,
                ISNULL(p.TarifPrice, 0.0) AS TarifPrice,
                d.ServiceType,
                d.DisciplineId,
                d.TestGroupId,
                d.SpecimenId,
                d.SnomedSpecimenCode
            FROM BILRG_LabTestDefinition d
            OUTER APPLY (
                SELECT COUNT(*) AS ComponentCount
                FROM BILRG_LabTestComponent tc
                WHERE tc.TestDefinitionId = d.TestDefinitionId
            ) c
            OUTER APPLY (
                SELECT TOP 1 nt.Nilai AS TarifPrice
                FROM BILRG_NilaiTarif nt
                WHERE nt.TarifId = d.TarifId
                ORDER BY 
                    CASE 
                        WHEN nt.TipeTarifId = 'UMUM' AND nt.KelasId = 'III' THEN 1
                        WHEN nt.TipeTarifId = 'RJ'   AND nt.KelasId = 'III' THEN 2
                        WHEN nt.TipeTarifId = ''     AND nt.KelasId = ''    THEN 3
                        ELSE 4
                    END,
                    nt.NilaiTarifId DESC
            ) p
            WHERE d.VodUser = ''
              AND (@ActiveOnly = 0 OR d.IsActive = 1)
              AND (@TarifId IS NULL OR @TarifId = '' OR d.TarifId = @TarifId)
              AND (
                  @Search IS NULL OR @Search = ''
                  OR d.LabTestCode LIKE @SearchPattern
                  OR d.LabTestName LIKE @SearchPattern
                  OR d.TarifCode LIKE @SearchPattern
                  OR d.TarifId LIKE @SearchPattern
                  OR d.TarifName LIKE @SearchPattern
                  OR d.SpecimenType LIKE @SearchPattern
              )
            ORDER BY d.LabTestCode
            """;

        var searchPattern = string.IsNullOrWhiteSpace(filter.Search)
            ? null
            : $"%{filter.Search.Trim()}%";

        var dp = new DynamicParameters();
        dp.AddParam("@ActiveOnly", filter.ActiveOnly ? 1 : 0, SqlDbType.Bit);
        dp.AddParam("@TarifId", filter.TarifId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Search", filter.Search ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SearchPattern", searchPattern ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<LabTestDefinitionViewDto>(sql, dp) ?? Enumerable.Empty<LabTestDefinitionViewDto>();
    }

    public string? GetMaxTestDefinitionId()
    {
        const string sql = """
            SELECT MAX(TestDefinitionId) AS MaxId
            FROM BILRG_LabTestDefinition
            WHERE LEFT(TestDefinitionId, 3) = 'LTD'
              AND LEN(TestDefinitionId) = 7
              AND VodUser = ''
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<string?>(sql);
    }

    public LabTestDefinitionDto? GetActiveByTarifId(string tarifId, string? excludeTestDefinitionId)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_LabTestDefinition
            WHERE TarifId = @TarifId
              AND IsActive = 1
              AND VodUser = ''
              AND (@ExcludeId IS NULL OR @ExcludeId = '' OR TestDefinitionId <> @ExcludeId)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TarifId", tarifId, SqlDbType.VarChar);
        dp.AddParam("@ExcludeId", excludeTestDefinitionId ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<LabTestDefinitionDto>(sql, dp);
    }

    private static DynamicParameters BuildParams(LabTestDefinitionDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@TestDefinitionId", dto.TestDefinitionId, SqlDbType.VarChar);
        dp.AddParam("@TarifId", dto.TarifId, SqlDbType.VarChar);
        dp.AddParam("@TarifCode", dto.TarifCode, SqlDbType.VarChar);
        dp.AddParam("@TarifName", dto.TarifName, SqlDbType.VarChar);
        dp.AddParam("@LabTestCode", dto.LabTestCode, SqlDbType.VarChar);
        dp.AddParam("@LabTestName", dto.LabTestName, SqlDbType.VarChar);
        dp.AddParam("@SpecimenType", dto.SpecimenType, SqlDbType.VarChar);
        dp.AddParam("@VacutainerType", dto.VacutainerType, SqlDbType.Int);
        dp.AddParam("@IsActive", dto.IsActive, SqlDbType.Bit);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.AddParam("@UpdDate", dto.UpdDate, SqlDbType.DateTime);
        dp.AddParam("@VodUser", dto.VodUser, SqlDbType.VarChar);
        dp.AddParam("@VodDate", dto.VodDate, SqlDbType.DateTime);
        dp.AddParam("@ServiceType", dto.ServiceType, SqlDbType.Int);
        dp.AddParam("@DisciplineId", dto.DisciplineId, SqlDbType.VarChar);
        dp.AddParam("@TestGroupId", dto.TestGroupId, SqlDbType.VarChar);
        dp.Add("@SpecimenId", dto.SpecimenId, DbType.String);
        dp.Add("@SnomedSpecimenCode", dto.SnomedSpecimenCode, DbType.String);
        return dp;
    }
}
