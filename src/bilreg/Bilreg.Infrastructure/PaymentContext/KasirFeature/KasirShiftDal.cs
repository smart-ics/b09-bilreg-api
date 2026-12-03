using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.PaymentContext.KasirFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PaymentContext.KasirFeature;

public class KasirShiftDal : IKasirShiftDal
{
    private const string SelectColumns = """
        ShiftId, TglShift, KodeShift, KasirId, Loket, TglJamBuka,
        SaldoAwal, TglJamTutup, SaldoAkhirFisik, TotalTerimaSistem,
        TotalKeluarSistem, StatusShift,
        crttgl, crtjam, crtusr, updtgl, updjam, updusr,
        NoLapKas, IsLapKasKosong, KeteranganSelisih, SupervisorId,
        LastVoidedLapKas, TglVoid, JamVoid, PetugasVoid, AlasanVoid, KasirName
        """;

    private readonly DatabaseOptions _opt;

    public KasirShiftDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(KasirShiftDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_KasirShift (
                ShiftId, TglShift, KodeShift, KasirId, KasirName, Loket, TglJamBuka,
                SaldoAwal, TglJamTutup, SaldoAkhirFisik, TotalTerimaSistem,
                TotalKeluarSistem, StatusShift,
                crttgl, crtjam, crtusr, updtgl, updjam, updusr,
                NoLapKas, IsLapKasKosong, KeteranganSelisih, SupervisorId,
                LastVoidedLapKas, TglVoid, JamVoid, PetugasVoid, AlasanVoid
            ) VALUES (
                @ShiftId, @TglShift, @KodeShift, @KasirId, @KasirName, @Loket, @TglJamBuka,
                @SaldoAwal, @TglJamTutup, @SaldoAkhirFisik, @TotalTerimaSistem,
                @TotalKeluarSistem, @StatusShift,
                @crttgl, @crtjam, @crtusr, @updtgl, @updjam, @updusr,
                @NoLapKas, @IsLapKasKosong, @KeteranganSelisih, @SupervisorId,
                @LastVoidedLapKas, @TglVoid, @JamVoid, @PetugasVoid, @AlasanVoid
            )
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ShiftId", dto.ShiftId, SqlDbType.VarChar);
        dp.AddParam("@TglShift", dto.TglShift, SqlDbType.VarChar);
        dp.AddParam("@KodeShift", dto.KodeShift, SqlDbType.VarChar);
        dp.AddParam("@KasirId", dto.KasirId, SqlDbType.VarChar);
        dp.AddParam("@KasirName", dto.KasirName ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Loket", dto.Loket ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@TglJamBuka", dto.TglJamBuka, SqlDbType.VarChar);
        dp.AddParam("@SaldoAwal", dto.SaldoAwal, SqlDbType.Decimal);
        dp.AddParam("@TglJamTutup", dto.TglJamTutup, SqlDbType.VarChar);
        dp.AddParam("@SaldoAkhirFisik", dto.SaldoAkhirFisik, SqlDbType.Decimal);
        dp.AddParam("@TotalTerimaSistem", dto.TotalTerimaSistem, SqlDbType.Decimal);
        dp.AddParam("@TotalKeluarSistem", dto.TotalKeluarSistem, SqlDbType.Decimal);
        dp.AddParam("@StatusShift", dto.StatusShift, SqlDbType.VarChar);
        dp.AddParam("@crttgl", dto.crttgl, SqlDbType.VarChar);
        dp.AddParam("@crtjam", dto.crtjam, SqlDbType.VarChar);
        dp.AddParam("@crtusr", dto.crtusr, SqlDbType.VarChar);
        dp.AddParam("@updtgl", dto.updtgl, SqlDbType.VarChar);
        dp.AddParam("@updjam", dto.updjam, SqlDbType.VarChar);
        dp.AddParam("@updusr", dto.updusr, SqlDbType.VarChar);
        dp.AddParam("@NoLapKas", dto.NoLapKas ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@IsLapKasKosong", dto.IsLapKasKosong, SqlDbType.Bit);
        dp.AddParam("@KeteranganSelisih", dto.KeteranganSelisih ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SupervisorId", dto.SupervisorId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@LastVoidedLapKas", dto.LastVoidedLapKas ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@TglVoid", string.IsNullOrWhiteSpace(dto.TglVoid) ? "3000-01-01" : dto.TglVoid, SqlDbType.VarChar);
        dp.AddParam("@JamVoid", string.IsNullOrWhiteSpace(dto.JamVoid) ? "00:00:00" : dto.JamVoid, SqlDbType.VarChar);
        dp.AddParam("@PetugasVoid", dto.PetugasVoid ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@AlasanVoid", dto.AlasanVoid ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void Update(KasirShiftDto dto)
    {
        const string sql = """
            UPDATE BILRG_KasirShift
            SET TglShift = @TglShift,
                KodeShift = @KodeShift,
                KasirId = @KasirId,
                KasirName = @KasirName,
                Loket = @Loket,
                TglJamBuka = @TglJamBuka,
                SaldoAwal = @SaldoAwal,
                TglJamTutup = @TglJamTutup,
                SaldoAkhirFisik = @SaldoAkhirFisik,
                TotalTerimaSistem = @TotalTerimaSistem,
                TotalKeluarSistem = @TotalKeluarSistem,
                StatusShift = @StatusShift,
                updtgl = @updtgl,
                updjam = @updjam,
                updusr = @updusr,
                NoLapKas = @NoLapKas,
                IsLapKasKosong = @IsLapKasKosong,
                KeteranganSelisih = @KeteranganSelisih,
                SupervisorId = @SupervisorId,
                LastVoidedLapKas = @LastVoidedLapKas,
                TglVoid = @TglVoid,
                JamVoid = @JamVoid,
                PetugasVoid = @PetugasVoid,
                AlasanVoid = @AlasanVoid
            WHERE ShiftId = @ShiftId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ShiftId", dto.ShiftId, SqlDbType.VarChar);
        dp.AddParam("@TglShift", dto.TglShift, SqlDbType.VarChar);
        dp.AddParam("@KodeShift", dto.KodeShift, SqlDbType.VarChar);
        dp.AddParam("@KasirId", dto.KasirId, SqlDbType.VarChar);
        dp.AddParam("@KasirName", dto.KasirName ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Loket", dto.Loket ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@TglJamBuka", dto.TglJamBuka, SqlDbType.VarChar);
        dp.AddParam("@SaldoAwal", dto.SaldoAwal, SqlDbType.Decimal);
        dp.AddParam("@TglJamTutup", dto.TglJamTutup, SqlDbType.VarChar);
        dp.AddParam("@SaldoAkhirFisik", dto.SaldoAkhirFisik, SqlDbType.Decimal);
        dp.AddParam("@TotalTerimaSistem", dto.TotalTerimaSistem, SqlDbType.Decimal);
        dp.AddParam("@TotalKeluarSistem", dto.TotalKeluarSistem, SqlDbType.Decimal);
        dp.AddParam("@StatusShift", dto.StatusShift, SqlDbType.VarChar);
        dp.AddParam("@updtgl", dto.updtgl, SqlDbType.VarChar);
        dp.AddParam("@updjam", dto.updjam, SqlDbType.VarChar);
        dp.AddParam("@updusr", dto.updusr, SqlDbType.VarChar);
        dp.AddParam("@NoLapKas", dto.NoLapKas ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@IsLapKasKosong", dto.IsLapKasKosong, SqlDbType.Bit);
        dp.AddParam("@KeteranganSelisih", dto.KeteranganSelisih ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@SupervisorId", dto.SupervisorId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@LastVoidedLapKas", dto.LastVoidedLapKas ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@TglVoid", string.IsNullOrWhiteSpace(dto.TglVoid) ? "3000-01-01" : dto.TglVoid, SqlDbType.VarChar);
        dp.AddParam("@JamVoid", string.IsNullOrWhiteSpace(dto.JamVoid) ? "00:00:00" : dto.JamVoid, SqlDbType.VarChar);
        dp.AddParam("@PetugasVoid", dto.PetugasVoid ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@AlasanVoid", dto.AlasanVoid ?? string.Empty, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public KasirShiftDto GetData(IKasirShiftKey key)
    {
        const string sql = $"""
            SELECT
                {SelectColumns}
            FROM BILRG_KasirShift
            WHERE ShiftId = @ShiftId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ShiftId", key.ShiftId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ReadSingle<KasirShiftDto>(sql, dp);
    }

    public KasirShiftDto? GetActiveShift(string kasirId)
    {
        const string sql = $"""
            SELECT TOP 1
                {SelectColumns}
            FROM BILRG_KasirShift
            WHERE KasirId = @KasirId AND StatusShift = 'BUKA'
            ORDER BY TglJamBuka DESC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@KasirId", kasirId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ReadSingle<KasirShiftDto>(sql, dp);
    }

    public IEnumerable<KasirShiftDto> ListByTgl(string tglShift)
    {
        const string sql = $"""
            SELECT
                {SelectColumns}
            FROM BILRG_KasirShift
            WHERE TglShift = @TglShift
            ORDER BY TglJamBuka ASC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@TglShift", tglShift, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<KasirShiftDto>(sql, dp);
    }

    public IEnumerable<KasirShiftDto> ListHistory(
        string? tglDari,
        string? tglSampai,
        string? kasirId,
        string? statusShift)
    {
        var conditions = new List<string>();
        var dp = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(tglDari))
        {
            conditions.Add("TglShift >= @TglDari");
            dp.AddParam("@TglDari", tglDari.Trim(), SqlDbType.VarChar);
        }

        if (!string.IsNullOrWhiteSpace(tglSampai))
        {
            conditions.Add("TglShift <= @TglSampai");
            dp.AddParam("@TglSampai", tglSampai.Trim(), SqlDbType.VarChar);
        }

        if (!string.IsNullOrWhiteSpace(kasirId))
        {
            conditions.Add("KasirId = @KasirId");
            dp.AddParam("@KasirId", kasirId.Trim(), SqlDbType.VarChar);
        }

        if (!string.IsNullOrWhiteSpace(statusShift))
        {
            conditions.Add("StatusShift = @StatusShift");
            dp.AddParam("@StatusShift", statusShift.Trim().ToUpperInvariant(), SqlDbType.VarChar);
        }

        var whereClause = conditions.Count > 0
            ? $"WHERE {string.Join(" AND ", conditions)}"
            : string.Empty;

        var sql = $"""
            SELECT
                {SelectColumns}
            FROM BILRG_KasirShift
            {whereClause}
            ORDER BY TglJamBuka DESC
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<KasirShiftDto>(sql, dp);
    }
}
