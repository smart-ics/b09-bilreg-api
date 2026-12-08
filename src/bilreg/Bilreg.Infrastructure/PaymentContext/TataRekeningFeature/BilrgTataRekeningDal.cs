using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PaymentContext.TataRekeningFeature;

public interface IBilrgTataRekeningDal :
    IInsert<BilrgTataRekeningDto>,
    IUpdate<BilrgTataRekeningDto>,
    IDelete<IRegKey>,
    IGetData<BilrgTataRekeningDto, IRegKey>
{
    int UpdateConditional(BilrgTataRekeningDto dto, int expectedVersion);
    IEnumerable<TataRekeningQueueDto> ListDataQueue(int? jenisReg = null);
}

public class BilrgTataRekeningDal :
    IBilrgTataRekeningDal,
    Bilreg.Application.PaymentContext.TataRekeningFeature.IBilrgTataRekeningDal
{
    private readonly DatabaseOptions _opt;
    private readonly ISqlConnectionScope _connectionScope;

    public BilrgTataRekeningDal(IOptions<DatabaseOptions> opt, ISqlConnectionScope? connectionScope = null)
    {
        _opt = opt.Value;
        _connectionScope = connectionScope ?? new SqlConnectionScope(opt);
    }

    private SqlConnection GetConnection() => _connectionScope.GetConnection();

    public void Insert(BilrgTataRekeningDto model)
    {
        const string sql = """
            INSERT INTO BILRG_TataRekening(
                RegId, Status, PetugasVerif, DischargeDate,
                FinVerifStatus, FinVerifPetugas, FinVerifDate,
                IsAllocated, SettlementInitiated, Version)
            VALUES(
                @RegId, @Status, @PetugasVerif, @DischargeDate,
                @FinVerifStatus, @FinVerifPetugas, @FinVerifDate,
                @IsAllocated, @SettlementInitiated, @Version)
            """;
        var conn = GetConnection();
        conn.Execute(sql, BuildParams(model));
    }

    public void Update(BilrgTataRekeningDto model)
    {
        const string sql = """
            UPDATE
                BILRG_TataRekening
            SET
                Status = @Status,
                PetugasVerif = @PetugasVerif,
                DischargeDate = @DischargeDate,
                FinVerifStatus = @FinVerifStatus,
                FinVerifPetugas = @FinVerifPetugas,
                FinVerifDate = @FinVerifDate,
                IsAllocated = @IsAllocated,
                SettlementInitiated = @SettlementInitiated,
                Version = Version + 1
            WHERE
                RegId = @RegId
            """;
        var conn = GetConnection();
        conn.Execute(sql, BuildParams(model));
    }

    public int UpdateConditional(BilrgTataRekeningDto dto, int expectedVersion)
    {
        const string sql = """
            UPDATE BILRG_TataRekening
            SET Status = @Status,
                PetugasVerif = @PetugasVerif,
                DischargeDate = @DischargeDate,
                FinVerifStatus = @FinVerifStatus,
                FinVerifPetugas = @FinVerifPetugas,
                FinVerifDate = @FinVerifDate,
                IsAllocated = @IsAllocated,
                SettlementInitiated = @SettlementInitiated,
                Version = Version + 1
            WHERE RegId = @RegId
              AND Version = @ExpectedVersion
            """;

        var dp = BuildParams(dto);
        dp.AddParam("@ExpectedVersion", expectedVersion, SqlDbType.Int);

        var conn = GetConnection();
        return conn.Execute(sql, dp);
    }

    public void Delete(IRegKey key)
    {
        const string sql = """
            DELETE FROM
                BILRG_TataRekening
            WHERE
                RegId = @RegId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", key.RegId, SqlDbType.VarChar);

        var conn = GetConnection();
        conn.Execute(sql, dp);
    }

    public BilrgTataRekeningDto GetData(IRegKey key)
    {
        const string sql = """
            SELECT
                RegId,
                Status,
                PetugasVerif,
                DischargeDate AS FinalizationDate,
                FinVerifStatus,
                FinVerifPetugas,
                FinVerifDate,
                IsAllocated,
                SettlementInitiated,
                Version
            FROM
                BILRG_TataRekening
            WHERE
                RegId = @RegId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", key.RegId, SqlDbType.VarChar);

        var conn = GetConnection();
        return conn.ReadSingle<BilrgTataRekeningDto>(sql, dp);
    }

    public IEnumerable<TataRekeningQueueDto> ListDataQueue(int? jenisReg = null)
    {
        const string sql = """
            SELECT
                tr.RegId,
                ra.RegDate,
                ra.PasienId,
                ra.JenisReg,
                ra.LayananId,
                ra.DokterId,
                ra.TipeJaminanId,
                ISNULL(mr.fs_nm_pasien, '') AS PasienName,
                ISNULL(mr.fd_tgl_lahir, '3000-01-01') AS TglLahir,
                ISNULL(mr.fs_jns_kelamin, '-') AS Gender,
                ISNULL(lyn.fs_nm_layanan, '') AS LayananName,
                ISNULL(peg.fs_nm_peg, '') AS DokterName,
                ISNULL(jam.fs_nm_tipe_jaminan, '') AS TipeJaminanName,
                tr.Status AS StatusTataRekening
            FROM BILRG_TataRekening tr
            INNER JOIN BILRG_RegAktif ra ON tr.RegId = ra.RegId
            LEFT JOIN tc_mr mr ON ra.PasienId = mr.fs_mr
            LEFT JOIN ta_layanan lyn ON ra.LayananId = lyn.fs_kd_layanan
            LEFT JOIN td_peg peg ON ra.DokterId = peg.fs_kd_peg
            LEFT JOIN ta_tipe_jaminan jam ON ra.TipeJaminanId = jam.fs_kd_tipe_jaminan
            WHERE (@JenisReg IS NULL OR ra.JenisReg = @JenisReg)
            ORDER BY ra.RegDate DESC, tr.RegId DESC
            """;

        var dp = new DynamicParameters();
        dp.Add("@JenisReg", jenisReg?.ToString(), DbType.String);

        var conn = GetConnection();
        return conn.Read<TataRekeningQueueDto>(sql, dp);
    }

    private static DynamicParameters BuildParams(BilrgTataRekeningDto model)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", model.RegId, SqlDbType.VarChar);
        dp.AddParam("@Status", model.Status, SqlDbType.Int);
        dp.AddParam("@PetugasVerif", model.PetugasVerif, SqlDbType.VarChar);
        dp.AddParam("@DischargeDate", model.FinalizationDate, SqlDbType.DateTime);
        dp.AddParam("@FinVerifStatus", model.FinVerifStatus, SqlDbType.Int);
        dp.AddParam("@FinVerifPetugas", model.FinVerifPetugas, SqlDbType.VarChar);
        dp.AddParam("@FinVerifDate", model.FinVerifDate, SqlDbType.DateTime);
        dp.AddParam("@IsAllocated", model.IsAllocated, SqlDbType.Bit);
        dp.AddParam("@SettlementInitiated", model.SettlementInitiated, SqlDbType.Bit);
        dp.AddParam("@Version", model.Version, SqlDbType.Int);
        return dp;
    }
}
