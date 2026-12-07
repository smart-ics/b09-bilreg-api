using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;

namespace Bilreg.Infrastructure.PaymentContext.TataRekeningFeature;

public interface ITaRegistrasi3Dal :
    IDelete<IRegKey>,
    IListData<TaRegistrasi3Dto, IRegKey>,
    IInsertBulk<TaRegistrasi3Dto>
{
}

public class TaRegistrasi3Dal : ITaRegistrasi3Dal
{
    private const string DefaultKasirCoaId = "1499901";
    private readonly DatabaseOptions _opt;
    private readonly ISqlConnectionScope _connectionScope;

    public TaRegistrasi3Dal(IOptions<DatabaseOptions> opt, ISqlConnectionScope? connectionScope = null)
    {
        _opt = opt.Value;
        _connectionScope = connectionScope ?? new SqlConnectionScope(opt);
    }

    private SqlConnection GetConnection() => _connectionScope.GetConnection();

    public void Delete(IRegKey key)
    {
        const string sql = """
            DELETE FROM
                ta_registrasi3
            WHERE
                fs_kd_reg = @RegId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", key.RegId, SqlDbType.VarChar);

        var conn = GetConnection();
        conn.Execute(sql, dp);
    }

    public IEnumerable<TaRegistrasi3Dto> ListData(IRegKey key)
    {
        const string sql = """
            SELECT
                aa.fs_kd_reg,
                aa.fs_kd_bayar,
                ISNULL(bb.fs_nm_tipe_jaminan, '') AS fs_nm_bayar,
                aa.fn_jasa,
                aa.fn_obat,
                aa.fs_kd_rek,
                ISNULL(bb.fb_subsidi, 0) AS fb_subsidi
            FROM
                ta_registrasi3 aa
                LEFT JOIN ta_tipe_jaminan bb ON aa.fs_kd_bayar = bb.fs_kd_tipe_jaminan
            WHERE
                aa.fs_kd_reg = @RegId
            """;
        var dp = new DynamicParameters();
        dp.AddParam("@RegId", key.RegId, SqlDbType.VarChar);

        var conn = GetConnection();
        return conn.Read<TaRegistrasi3Dto>(sql, dp);
    }

    public void Insert(IEnumerable<TaRegistrasi3Dto> models)
    {
        const string sql = """
            INSERT INTO ta_registrasi3(
                fs_kd_reg, fs_kd_bayar, fn_jasa, fn_obat, fs_kd_rek)
            VALUES(
                @fs_kd_reg, @fs_kd_bayar, @fn_jasa, @fn_obat, @fs_kd_rek)
            """;

        var list = models.ToList();
        if (list.Count == 0)
            return;

        var conn = GetConnection();
        conn.Execute(sql, list.Select(item => new
        {
            fs_kd_reg = item.fs_kd_reg,
            fs_kd_bayar = item.fs_kd_bayar,
            fn_jasa = item.fn_jasa,
            fn_obat = item.fn_obat,
            fs_kd_rek = NormalizeCoa(item.fs_kd_bayar, item.fs_kd_rek, item.fb_subsidi)
        }));
    }

    private static string NormalizeCoa(string paymentId, string coaId, bool isTipeJaminan)
    {
        if (string.Equals(paymentId, "BYKAS", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(coaId) ||
                string.Equals(coaId.Trim(), "BYKAS", StringComparison.OrdinalIgnoreCase) ||
                coaId.Trim() == "-")
            {
                return DefaultKasirCoaId;
            }
        }
        else if (string.Equals(paymentId, "BYPRI", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(coaId) ||
                string.Equals(coaId.Trim(), "BYPRI", StringComparison.OrdinalIgnoreCase) ||
                coaId.Trim() == "-")
            {
                return "1321000";
            }
        }
        else if (string.Equals(paymentId, "BYDPU", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(paymentId, "BYDPK", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(coaId) ||
                string.Equals(coaId.Trim(), paymentId, StringComparison.OrdinalIgnoreCase) ||
                coaId.Trim() == "-")
            {
                return "4210000";
            }
        }
        else if (isTipeJaminan || (paymentId is not ("BYKAS" or "BYPRI" or "BYDPU" or "BYDPK" or "BYVCH")))
        {
            if (string.IsNullOrWhiteSpace(coaId) ||
                string.Equals(coaId.Trim(), paymentId, StringComparison.OrdinalIgnoreCase) ||
                coaId.Trim() == "-")
            {
                return "1323000";
            }
        }

        return coaId;
    }
}
