using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.RadContext.RadExpertiseFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.RadContext.RadExpertiseFeature;

public class RadExpertiseTemplateDal : IRadExpertiseTemplateDal
{
    private const string SelectColumns = """
        TemplateId, TemplateName, Modality, TarifId, TarifName,
        FindingsTemplate, ImpressionTemplate, RecommendationTemplate, IsActive,
        CrtUser, CrtDate, UpdUser, UpdDate, OwnerUserId
        """;

    private readonly DatabaseOptions _opt;

    public RadExpertiseTemplateDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public RadExpertiseTemplateDto? GetData(string templateId)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadExpertiseTemplate
            WHERE TemplateId = @TemplateId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TemplateId", templateId ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RadExpertiseTemplateDto>(sql, dp);
    }

    public IEnumerable<RadExpertiseTemplateDto> ListData(
        string? modality = null,
        string? tarifId = null,
        bool activeOnly = true,
        string? ownerUserId = null,
        bool includeGlobal = true)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadExpertiseTemplate
            WHERE 1 = 1
            """;

        var dp = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(modality))
        {
            sql += " AND Modality IN @Modalities";
            dp.Add("@Modalities", ExpandModalityAliases(modality));
        }

        if (!string.IsNullOrWhiteSpace(tarifId))
        {
            sql += " AND TarifId = @TarifId";
            dp.AddParam("@TarifId", tarifId.Trim(), SqlDbType.VarChar);
        }

        if (activeOnly)
            sql += " AND IsActive = 1";

        if (!string.IsNullOrWhiteSpace(ownerUserId))
        {
            sql += includeGlobal
                ? " AND (OwnerUserId = @OwnerUserId OR OwnerUserId = '')"
                : " AND OwnerUserId = @OwnerUserId";
            dp.AddParam("@OwnerUserId", ownerUserId.Trim(), SqlDbType.VarChar);
        }
        else if (!includeGlobal)
        {
            sql += " AND OwnerUserId <> ''";
        }

        sql += " ORDER BY Modality ASC, TemplateName ASC";

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RadExpertiseTemplateDto>(sql, dp) ?? Enumerable.Empty<RadExpertiseTemplateDto>();
    }

    public void Insert(RadExpertiseTemplateDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_RadExpertiseTemplate (
                TemplateId, TemplateName, Modality, TarifId, TarifName,
                FindingsTemplate, ImpressionTemplate, RecommendationTemplate, OwnerUserId, IsActive,
                CrtUser, CrtDate, UpdUser, UpdDate
            ) VALUES (
                @TemplateId, @TemplateName, @Modality, @TarifId, @TarifName,
                @FindingsTemplate, @ImpressionTemplate, @RecommendationTemplate, @OwnerUserId, @IsActive,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate
            )
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(RadExpertiseTemplateDto dto)
    {
        const string sql = """
            UPDATE BILRG_RadExpertiseTemplate
            SET TemplateName = @TemplateName,
                Modality = @Modality,
                TarifId = @TarifId,
                TarifName = @TarifName,
                FindingsTemplate = @FindingsTemplate,
                ImpressionTemplate = @ImpressionTemplate,
                RecommendationTemplate = @RecommendationTemplate,
                OwnerUserId = @OwnerUserId,
                IsActive = @IsActive,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate
            WHERE TemplateId = @TemplateId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(string templateId)
    {
        const string sql = """
            DELETE FROM BILRG_RadExpertiseTemplate
            WHERE TemplateId = @TemplateId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TemplateId", templateId ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    private static DynamicParameters BuildParams(RadExpertiseTemplateDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@TemplateId", dto.TemplateId, SqlDbType.VarChar);
        dp.AddParam("@TemplateName", dto.TemplateName, SqlDbType.VarChar);
        dp.AddParam("@Modality", dto.Modality, SqlDbType.VarChar);
        dp.AddParam("@TarifId", dto.TarifId, SqlDbType.VarChar);
        dp.AddParam("@TarifName", dto.TarifName, SqlDbType.VarChar);
        dp.AddParam("@FindingsTemplate", dto.FindingsTemplate, SqlDbType.NVarChar);
        dp.AddParam("@ImpressionTemplate", dto.ImpressionTemplate, SqlDbType.NVarChar);
        dp.AddParam("@RecommendationTemplate", dto.RecommendationTemplate, SqlDbType.NVarChar);
        dp.AddParam("@OwnerUserId", dto.OwnerUserId, SqlDbType.VarChar);
        dp.AddParam("@IsActive", dto.IsActive, SqlDbType.Bit);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.AddParam("@CrtDate", dto.CrtDate, SqlDbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.AddParam("@UpdDate", dto.UpdDate, SqlDbType.DateTime);
        return dp;
    }

    internal static string[] ExpandModalityAliases(string modality)
    {
        var normalized = modality.Trim().ToUpperInvariant();
        return normalized switch
        {
            "MR" or "MRI" => ["MR", "MRI"],
            "US" or "USG" => ["US", "USG"],
            _ => [normalized]
        };
    }
}
