using System.Data;
using System.Data.SqlClient;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.PurchaseContext.ReturBeliFeature;

public interface IReturBeliDal :
    IInsert<ReturBeliDto>,
    IUpdate<ReturBeliDto>,
    IDelete<IReturBeliKey>,
    IGetData<ReturBeliDto, IReturBeliKey>,
    IListData<ReturBeliDto, Periode>
{
}

public class ReturBeliDal : IReturBeliDal
{
    private static readonly DateTime SentinelDate = new(3000, 1, 1);
    private readonly DatabaseOptions _opt;

    public ReturBeliDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(ReturBeliDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_ReturBeli (
                ReturBeliId, ReturBeliDate, SupplierId, GudangId, DoReffId,
                AlasanRetur, Kompensasi, [Status],
                SubTotal, TaxTotal, Pembulatan, GrandTotal,
                CreatedBy, CreatedAt, ModifiedBy, ModifiedAt,
                ConfirmedBy, ConfirmedAt, VoidedBy, VoidedAt, VoidReason
            ) VALUES (
                @ReturBeliId, @ReturBeliDate, @SupplierId, @GudangId, @DoReffId,
                @AlasanRetur, @Kompensasi, @Status,
                @SubTotal, @TaxTotal, @Pembulatan, @GrandTotal,
                @CreatedBy, @CreatedAt, @ModifiedBy, @ModifiedAt,
                @ConfirmedBy, @ConfirmedAt, @VoidedBy, @VoidedAt, @VoidReason
            )
            """;

        var dp = BuildWriteParams(dto);
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void Update(ReturBeliDto dto)
    {
        const string sql = """
            UPDATE BILRG_ReturBeli SET
                ReturBeliDate = @ReturBeliDate,
                SupplierId = @SupplierId,
                GudangId = @GudangId,
                DoReffId = @DoReffId,
                AlasanRetur = @AlasanRetur,
                Kompensasi = @Kompensasi,
                [Status] = @Status,
                SubTotal = @SubTotal,
                TaxTotal = @TaxTotal,
                Pembulatan = @Pembulatan,
                GrandTotal = @GrandTotal,
                ModifiedBy = @ModifiedBy,
                ModifiedAt = @ModifiedAt,
                ConfirmedBy = @ConfirmedBy,
                ConfirmedAt = @ConfirmedAt,
                VoidedBy = @VoidedBy,
                VoidedAt = @VoidedAt,
                VoidReason = @VoidReason
            WHERE
                ReturBeliId = @ReturBeliId
            """;

        var dp = BuildWriteParams(dto);
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public void Delete(IReturBeliKey key)
    {
        const string sql = """
            DELETE FROM BILRG_ReturBeli
            WHERE ReturBeliId = @ReturBeliId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ReturBeliId", key.ReturBeliId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public ReturBeliDto GetData(IReturBeliKey key)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.ReturBeliId = @ReturBeliId
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@ReturBeliId", key.ReturBeliId, SqlDbType.VarChar);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ReadSingle<ReturBeliDto>(sql, dp);
    }

    public IEnumerable<ReturBeliDto> ListData(Periode filter)
    {
        var sql = $"""
            {SelectClause()}
            WHERE
                aa.ReturBeliDate >= @Tgl1 AND aa.ReturBeliDate < @Tgl2NextDay
            ORDER BY
                aa.ReturBeliDate DESC, aa.ReturBeliId DESC
            """;

        var dp = new DynamicParameters();
        dp.AddParam("@Tgl1", filter.Tgl1.Date, SqlDbType.DateTime);
        dp.AddParam("@Tgl2NextDay", filter.Tgl2.Date.AddDays(1), SqlDbType.DateTime);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Read<ReturBeliDto>(sql, dp) ?? Enumerable.Empty<ReturBeliDto>();
    }

    private static DynamicParameters BuildWriteParams(ReturBeliDto dto)
    {
        var dp = new DynamicParameters();
        dp.AddParam("@ReturBeliId", dto.ReturBeliId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@ReturBeliDate", dto.ReturBeliDate != default ? dto.ReturBeliDate : SentinelDate, SqlDbType.DateTime);
        dp.AddParam("@SupplierId", dto.SupplierId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@GudangId", dto.GudangId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@DoReffId", dto.DoReffId ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@AlasanRetur", dto.AlasanRetur ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Kompensasi", dto.Kompensasi ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@Status", dto.Status ?? nameof(ReturBeliStatusEnum.Draft), SqlDbType.VarChar);
        dp.AddParam("@SubTotal", dto.SubTotal, SqlDbType.Decimal);
        dp.AddParam("@TaxTotal", dto.TaxTotal, SqlDbType.Decimal);
        dp.AddParam("@Pembulatan", dto.Pembulatan, SqlDbType.Decimal);
        dp.AddParam("@GrandTotal", dto.GrandTotal, SqlDbType.Decimal);
        dp.AddParam("@CreatedBy", dto.CreatedBy ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@CreatedAt", dto.CreatedAt != default ? dto.CreatedAt : SentinelDate, SqlDbType.DateTime);
        dp.AddParam("@ModifiedBy", dto.ModifiedBy ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@ModifiedAt", dto.ModifiedAt != default ? dto.ModifiedAt : SentinelDate, SqlDbType.DateTime);
        dp.AddParam("@ConfirmedBy", dto.ConfirmedBy ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@ConfirmedAt", dto.ConfirmedAt.HasValue && dto.ConfirmedAt.Value != default && dto.ConfirmedAt.Value.Year < 3000 ? dto.ConfirmedAt.Value : DBNull.Value, SqlDbType.DateTime);
        dp.AddParam("@VoidedBy", dto.VoidedBy ?? string.Empty, SqlDbType.VarChar);
        dp.AddParam("@VoidedAt", dto.VoidedAt.HasValue && dto.VoidedAt.Value != default && dto.VoidedAt.Value.Year < 3000 ? dto.VoidedAt.Value : DBNull.Value, SqlDbType.DateTime);
        dp.AddParam("@VoidReason", dto.VoidReason ?? string.Empty, SqlDbType.VarChar);
        return dp;
    }

    private static string SelectClause() => """
        SELECT
            aa.ReturBeliId,
            aa.ReturBeliDate,
            aa.SupplierId,
            ISNULL(sup.fs_nm_iii, '') AS SupplierName,
            aa.GudangId,
            ISNULL(lay.fs_nm_layanan, '') AS GudangName,
            aa.DoReffId,
            aa.AlasanRetur,
            aa.Kompensasi,
            aa.[Status],
            aa.SubTotal,
            aa.TaxTotal,
            aa.Pembulatan,
            aa.GrandTotal,
            aa.CreatedBy,
            aa.CreatedAt,
            CASE WHEN LTRIM(RTRIM(aa.CreatedBy)) = '' THEN '' ELSE ISNULL(NULLIF(LTRIM(RTRIM(pegCrt.fs_nm_peg)), ''), aa.CreatedBy) END AS CreatedUserName,
            aa.ModifiedBy,
            aa.ModifiedAt,
            CASE WHEN LTRIM(RTRIM(aa.ModifiedBy)) = '' THEN '' ELSE ISNULL(NULLIF(LTRIM(RTRIM(pegMod.fs_nm_peg)), ''), aa.ModifiedBy) END AS ModifiedUserName,
            aa.ConfirmedBy,
            aa.ConfirmedAt,
            CASE WHEN LTRIM(RTRIM(aa.ConfirmedBy)) = '' THEN '' ELSE ISNULL(NULLIF(LTRIM(RTRIM(pegConf.fs_nm_peg)), ''), aa.ConfirmedBy) END AS ConfirmedUserName,
            aa.VoidedBy,
            aa.VoidedAt,
            CASE WHEN LTRIM(RTRIM(aa.VoidedBy)) = '' THEN '' ELSE ISNULL(NULLIF(LTRIM(RTRIM(pegVoid.fs_nm_peg)), ''), aa.VoidedBy) END AS VoidedUserName,
            aa.VoidReason
        FROM
            BILRG_ReturBeli aa
            LEFT JOIN t_iii sup ON aa.SupplierId = sup.fs_kd_iii
            LEFT JOIN ta_layanan lay ON aa.GudangId = lay.fs_kd_layanan
            LEFT JOIN td_peg pegCrt ON aa.CreatedBy = pegCrt.fs_kd_peg
            LEFT JOIN td_peg pegMod ON aa.ModifiedBy = pegMod.fs_kd_peg
            LEFT JOIN td_peg pegConf ON aa.ConfirmedBy = pegConf.fs_kd_peg
            LEFT JOIN td_peg pegVoid ON aa.VoidedBy = pegVoid.fs_kd_peg
        """;
}
