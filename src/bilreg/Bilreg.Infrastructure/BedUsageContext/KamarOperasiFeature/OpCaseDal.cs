using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public interface IOpCaseDal :
    IInsert<OpCaseDto>,
    IUpdate<OpCaseDto>,
    IDelete<IOrderOpKey>,
    IGetData<OpCaseDto, IOrderOpKey>,
    IListData<OpCaseDto, Periode>
{
}

public class OpCaseDal : IOpCaseDal
{
    private readonly DatabaseOptions _opt;

    public OpCaseDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(OpCaseDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_OpCase(
                OrderOpId, OrderDate, NamaOperasi, PasienId, RegId, 
                ScheduleOpId, ScheduledDate,
                DischargeOpId, DischargedDate,
                StartedDate, FinishedDate,
                OrderOpState, StatusMaterialUsage, StatusBilling, StatusEmr,
                WhoChecklistJson, ActualTeamJson, RoomInDate, RoomOutDate,
                EarlyExitReason, EmrReferenceId)
            VALUES( 
                @OrderOpId, @OrderDate, @NamaOperasi, @PasienId, @RegId, 
                @ScheduleOpId, @ScheduledDate,
                @DischargeOpId, @DischargedDate,
                @StartedDate, @FinishedDate,
                @OrderOpState, @StatusMaterialUsage, @StatusBilling, @StatusEmr,
                @WhoChecklistJson, @ActualTeamJson, @RoomInDate, @RoomOutDate,
                @EarlyExitReason, @EmrReferenceId)
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", dto.OrderOpId, SqlDbType.VarChar);
        dp.AddParam("@OrderDate", dto.OrderDate, SqlDbType.DateTime);
        dp.AddParam("@NamaOperasi", dto.NamaOperasi, SqlDbType.VarChar);
        dp.AddParam("@PasienId", dto.PasienId, SqlDbType.VarChar);
        dp.AddParam("@RegId", dto.RegId, SqlDbType.VarChar);
        dp.AddParam("@ScheduleOpId", dto.ScheduleOpId, SqlDbType.VarChar);
        dp.AddParam("@ScheduledDate", dto.ScheduledDate, SqlDbType.DateTime);
        dp.AddParam("@DischargeOpId", dto.DischargeOpId, SqlDbType.VarChar);
        dp.AddParam("@DischargedDate", dto.DischargedDate, SqlDbType.DateTime);
        dp.AddParam("@StartedDate", dto.StartedDate, SqlDbType.DateTime);
        dp.AddParam("@FinishedDate", dto.FinishedDate, SqlDbType.DateTime);
        dp.AddParam("@OrderOpState", dto.OrderOpState, SqlDbType.Int);
        dp.AddParam("@StatusMaterialUsage", dto.StatusMaterialUsage, SqlDbType.VarChar);
        dp.AddParam("@StatusBilling", dto.StatusBilling, SqlDbType.VarChar);
        dp.AddParam("@StatusEmr", dto.StatusEmr, SqlDbType.VarChar);
        dp.AddParam("@WhoChecklistJson", dto.WhoChecklistJson, SqlDbType.VarChar);
        dp.AddParam("@ActualTeamJson", dto.ActualTeamJson, SqlDbType.VarChar);
        dp.AddParam("@RoomInDate", dto.RoomInDate, SqlDbType.DateTime);
        dp.AddParam("@RoomOutDate", dto.RoomOutDate, SqlDbType.DateTime);
        dp.AddParam("@EarlyExitReason", dto.EarlyExitReason, SqlDbType.VarChar);
        dp.AddParam("@EmrReferenceId", dto.EmrReferenceId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void Update(OpCaseDto dto)
    {
        const string sql = @"
           UPDATE 
               BILRG_OpCase
           SET
               OrderDate = @OrderDate,
               NamaOperasi = @NamaOperasi,
               PasienId = @PasienId,
               RegId = @RegId,
               ScheduleOpId = @ScheduleOpId,
               ScheduledDate = @ScheduledDate,
               DischargeOpId = @DischargeOpId,
               DischargedDate = @DischargedDate,
               StartedDate = @StartedDate,
               FinishedDate = @FinishedDate,
               OrderOpState = @OrderOpState,
               StatusMaterialUsage = @StatusMaterialUsage,
               StatusBilling = @StatusBilling,
               StatusEmr = @StatusEmr,
               WhoChecklistJson = @WhoChecklistJson,
               ActualTeamJson = @ActualTeamJson,
               RoomInDate = @RoomInDate,
               RoomOutDate = @RoomOutDate,
               EarlyExitReason = @EarlyExitReason,
               EmrReferenceId = @EmrReferenceId
           WHERE
               OrderOpId = @OrderOpId";

        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", dto.OrderOpId, SqlDbType.VarChar);
        dp.AddParam("@OrderDate", dto.OrderDate, SqlDbType.DateTime);
        dp.AddParam("@NamaOperasi", dto.NamaOperasi, SqlDbType.VarChar);
        dp.AddParam("@PasienId", dto.PasienId, SqlDbType.VarChar);
        dp.AddParam("@RegId", dto.RegId, SqlDbType.VarChar);
        dp.AddParam("@ScheduleOpId", dto.ScheduleOpId, SqlDbType.VarChar);
        dp.AddParam("@ScheduledDate", dto.ScheduledDate, SqlDbType.DateTime);
        dp.AddParam("@DischargeOpId", dto.DischargeOpId, SqlDbType.VarChar);
        dp.AddParam("@DischargedDate", dto.DischargedDate, SqlDbType.DateTime);
        dp.AddParam("@StartedDate", dto.StartedDate, SqlDbType.DateTime);
        dp.AddParam("@FinishedDate", dto.FinishedDate, SqlDbType.DateTime);
        dp.AddParam("@OrderOpState", dto.OrderOpState, SqlDbType.Int);
        dp.AddParam("@StatusMaterialUsage", dto.StatusMaterialUsage, SqlDbType.VarChar);
        dp.AddParam("@StatusBilling", dto.StatusBilling, SqlDbType.VarChar);
        dp.AddParam("@StatusEmr", dto.StatusEmr, SqlDbType.VarChar);
        dp.AddParam("@WhoChecklistJson", dto.WhoChecklistJson, SqlDbType.VarChar);
        dp.AddParam("@ActualTeamJson", dto.ActualTeamJson, SqlDbType.VarChar);
        dp.AddParam("@RoomInDate", dto.RoomInDate, SqlDbType.DateTime);
        dp.AddParam("@RoomOutDate", dto.RoomOutDate, SqlDbType.DateTime);
        dp.AddParam("@EarlyExitReason", dto.EarlyExitReason, SqlDbType.VarChar);
        dp.AddParam("@EmrReferenceId", dto.EmrReferenceId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void Delete(IOrderOpKey key)
    {
        const string sql = @"
           DELETE FROM 
                BILRG_OpCase
           WHERE
               OrderOpId = @OrderOpId";
        
        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", key.OrderOpId, SqlDbType.VarChar);
        
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public OpCaseDto GetData(IOrderOpKey key)
    {
        const string sql = """
           SELECT
               aa.OrderOpId, aa.OrderDate, aa.NamaOperasi, aa.PasienId, aa.RegId,
               aa.ScheduleOpId, aa.ScheduledDate, aa.DischargeOpId, aa.DischargedDate,
               aa.StartedDate, aa.FinishedDate,
               aa.OrderOpState,
               ISNULL(aa.StatusMaterialUsage, 'NO_MATERIAL') AS StatusMaterialUsage,
               ISNULL(aa.StatusBilling, 'PENDING') AS StatusBilling,
               ISNULL(aa.StatusEmr, 'NOT_STARTED') AS StatusEmr,
               ISNULL(aa.WhoChecklistJson, '') AS WhoChecklistJson,
               ISNULL(aa.ActualTeamJson, '') AS ActualTeamJson,
               ISNULL(aa.RoomInDate, '3000-01-01') AS RoomInDate,
               ISNULL(aa.RoomOutDate, '3000-01-01') AS RoomOutDate,
               ISNULL(aa.EarlyExitReason, '') AS EarlyExitReason,
               ISNULL(aa.EmrReferenceId, '') AS EmrReferenceId,
               ISNULL(bb.fs_nm_pasien, '') AS PasienName,
               ISNULL(bb.fd_tgl_lahir, '') AS TglLahir,
               ISNULL(bb.fs_jns_kelamin, '') AS Gender,
               ISNULL(cc.UrgencyLevel, 0) AS UrgencyLevel
           FROM 
               BILRG_OpCase aa
               LEFT JOIN tc_mr bb ON aa.PasienId = bb.fs_mr
               LEFT JOIN BILRG_OrderOp cc ON aa.OrderOpId = cc.OrderOpId
           WHERE
               aa.OrderOpId = @OrderOpId
           """;
        
        var dp = new DynamicParameters();
        dp.AddParam("@OrderOpId", key.OrderOpId, SqlDbType.VarChar);
        
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var result = conn.ReadSingle<OpCaseDto>(sql, dp);
        return result;
    }

    public IEnumerable<OpCaseDto> ListData(Periode periode)
    {
        const string sql = """
            SELECT
                aa.OrderOpId, aa.OrderDate, aa.NamaOperasi, aa.PasienId, aa.RegId,
                aa.ScheduleOpId, aa.ScheduledDate, aa.DischargeOpId, aa.DischargedDate,
                aa.StartedDate, aa.FinishedDate,
                aa.OrderOpState, aa.StatusMaterialUsage, aa.StatusBilling, aa.StatusEmr,
                aa.WhoChecklistJson, aa.ActualTeamJson, aa.RoomInDate, aa.RoomOutDate,
                aa.EarlyExitReason, aa.EmrReferenceId,
                ISNULL(bb.fs_nm_pasien, '') AS PasienName,
                ISNULL(bb.fd_tgl_lahir, '') AS TglLahir,
                ISNULL(bb.fs_jns_kelamin, '') AS Gender,
                ISNULL(cc.UrgencyLevel, 0) AS UrgencyLevel
            FROM
                BILRG_OpCase aa
                LEFT JOIN tc_mr bb ON aa.PasienId = bb.fs_mr
                LEFT JOIN BILRG_OrderOp cc ON aa.OrderOpId = cc.OrderOpId
            WHERE
                aa.OrderDate BETWEEN @Tgl1 AND @Tgl2
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@Tgl1", periode.Tgl1, SqlDbType.DateTime);
        dp.AddParam("@Tgl2", periode.Tgl2, SqlDbType.DateTime);
        
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<OpCaseDto>(sql, dp);
    }
}