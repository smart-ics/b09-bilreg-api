using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.RadContext.RadJadwalFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.RadContext.RadJadwalFeature;

public class RadScheduleParamDal : IRadScheduleParamDal
{
    private const string SelectColumns = """
        ScheduleParamId, Modality, TarifId, TarifName,
        DurationMinutes, TurnaroundBufferMinutes,
        PreparationNotes, LabRequirements, IsActive,
        CrtUser, CrtDate, UpdUser, UpdDate
        """;

    private readonly DatabaseOptions _opt;

    public RadScheduleParamDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public RadScheduleParamDto? GetData(string scheduleParamId)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadScheduleParam
            WHERE ScheduleParamId = @ScheduleParamId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ScheduleParamId", scheduleParamId ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RadScheduleParamDto>(sql, dp);
    }

    public RadScheduleParamDto? GetByModalityAndTarif(string modality, string tarifId)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadScheduleParam
            WHERE Modality IN @Modalities
              AND TarifId = @TarifId
            ORDER BY IsActive DESC, ScheduleParamId ASC
            """;

        var dp = new DynamicParameters();
        dp.Add("@Modalities", RadEquipmentDal.ExpandModalityAliases(modality ?? string.Empty));
        dp.AddParam("@TarifId", tarifId ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RadScheduleParamDto>(sql, dp);
    }

    public IEnumerable<RadScheduleParamDto> ListData(string? modality = null, bool activeOnly = true)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadScheduleParam
            WHERE 1 = 1
            """;

        var dp = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(modality))
        {
            sql += " AND Modality IN @Modalities";
            dp.Add("@Modalities", RadEquipmentDal.ExpandModalityAliases(modality));
        }

        if (activeOnly)
            sql += " AND IsActive = 1";

        sql += " ORDER BY Modality ASC, TarifId ASC, ScheduleParamId ASC";

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<RadScheduleParamDto>(sql, dp) ?? Enumerable.Empty<RadScheduleParamDto>();
    }

    public void Insert(RadScheduleParamDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_RadScheduleParam (
                ScheduleParamId, Modality, TarifId, TarifName,
                DurationMinutes, TurnaroundBufferMinutes,
                PreparationNotes, LabRequirements, IsActive,
                CrtUser, CrtDate, UpdUser, UpdDate
            ) VALUES (
                @ScheduleParamId, @Modality, @TarifId, @TarifName,
                @DurationMinutes, @TurnaroundBufferMinutes,
                @PreparationNotes, @LabRequirements, @IsActive,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate
            )
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(RadScheduleParamDto dto)
    {
        const string sql = """
            UPDATE BILRG_RadScheduleParam
            SET Modality = @Modality,
                TarifId = @TarifId,
                TarifName = @TarifName,
                DurationMinutes = @DurationMinutes,
                TurnaroundBufferMinutes = @TurnaroundBufferMinutes,
                PreparationNotes = @PreparationNotes,
                LabRequirements = @LabRequirements,
                IsActive = @IsActive,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate
            WHERE ScheduleParamId = @ScheduleParamId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(string scheduleParamId)
    {
        const string sql = """
            DELETE FROM BILRG_RadScheduleParam
            WHERE ScheduleParamId = @ScheduleParamId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ScheduleParamId", scheduleParamId ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    private static DynamicParameters BuildParams(RadScheduleParamDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@ScheduleParamId", dto.ScheduleParamId, SqlDbType.VarChar);
        dp.AddParam("@Modality", dto.Modality, SqlDbType.VarChar);
        dp.AddParam("@TarifId", dto.TarifId, SqlDbType.VarChar);
        dp.AddParam("@TarifName", dto.TarifName, SqlDbType.VarChar);
        dp.Add("@DurationMinutes", dto.DurationMinutes, DbType.Int32);
        dp.Add("@TurnaroundBufferMinutes", dto.TurnaroundBufferMinutes, DbType.Int32);
        dp.AddParam("@PreparationNotes", dto.PreparationNotes, SqlDbType.VarChar);
        dp.AddParam("@LabRequirements", dto.LabRequirements, SqlDbType.VarChar);
        dp.Add("@IsActive", dto.IsActive, DbType.Boolean);
        dp.AddParam("@CrtUser", dto.CrtUser, SqlDbType.VarChar);
        dp.Add("@CrtDate", dto.CrtDate, DbType.DateTime);
        dp.AddParam("@UpdUser", dto.UpdUser, SqlDbType.VarChar);
        dp.Add("@UpdDate", dto.UpdDate, DbType.DateTime);
        return dp;
    }
}
