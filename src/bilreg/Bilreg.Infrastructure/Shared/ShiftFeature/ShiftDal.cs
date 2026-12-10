using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.Shared.ShiftFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.Shared.ShiftFeature;

public class ShiftDal : IShiftDal
{
    private readonly DatabaseOptions _opt;

    private const string SelectColumns = """
        SELECT
            RTRIM(KodeShift) AS KodeShift,
            RTRIM(NamaShift) AS NamaShift,
            RTRIM(JamMulai) AS JamMulai,
            RTRIM(JamSelesai) AS JamSelesai,
            Urutan,
            IsAktif,
            RTRIM(Keterangan) AS Keterangan
        FROM BILRG_Shift
        """;

    public ShiftDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<ShiftDto> ListAktif()
    {
        const string sql = $"""
            {SelectColumns}
            WHERE IsAktif = 1
            ORDER BY Urutan, KodeShift
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ShiftDto>(sql);
    }

    public IEnumerable<ShiftDto> ListData()
    {
        const string sql = $"""
            {SelectColumns}
            ORDER BY Urutan, KodeShift
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ShiftDto>(sql);
    }

    public ShiftDto? GetData(string kodeShift)
    {
        const string sql = $"""
            {SelectColumns}
            WHERE KodeShift = @KodeShift
            """;

        var dp = new DynamicParameters();
        dp.Add("@KodeShift", kodeShift, DbType.String);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QuerySingleOrDefault<ShiftDto>(sql, dp);
    }
}
