using System.Globalization;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.AccountingContext.JurnalFeature;

/// <summary>
/// Pure domain builder untuk membentuk Jurnal Registrasi Keluar (RO########)
/// sesuai standar 4 blok akuntansi JURNAL-REGISTRASI-KELUAR-RO.
/// </summary>
public static class JurnalRoBuilder
{
    private const string FallbackRekAdm = "By Adm19";
    private const string FallbackRekMeterai = "By Meterai20";
    private const string FallbackRekBulatJasa = "By Bulat Jasa21";
    private const string FallbackRekBulatObat = "By Bulat Obat22";
    private const string FallbackRekPembayaran = "Pembayaran23";
    private const string FallbackRekPpdp = "PPDP24";

    public static JurnalType Build(JurnalRoContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);

        var reg8 = Right8(ctx.RegId);
        var mr8 = Right8(ctx.PasienId);
        var kodeJurnal = $"RO{reg8}";
        var kodeReg = $"RG{reg8}";

        var tglMasukStr = ctx.TglMasuk.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
        var tglKeluarStr = ctx.TglJamKeluar.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
        var refBukti1 = $"{kodeReg} - {mr8}";
        var ketHeader = $"{refBukti1}\n{ctx.NamaPasien}\nTgl : {tglMasukStr} s/d {tglKeluarStr}";

        var auditInfo = new AuditInfoType(
            ctx.PetugasId,
            ctx.TglJamKeluar.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ctx.TglJamKeluar.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        var keterangan = new JurnalKetType(ketHeader, refBukti1, string.Empty, string.Empty);
        var regReff = new RegReff(kodeReg, ctx.PasienId, ctx.NamaPasien);
        var pasienReff = new PasienReff(ctx.PasienId, ctx.NamaPasien, new DateOnly(3000, 1, 1), "-");

        var unitJk = new Jurnal2RLType(ctx.Unit, ctx.Jk);
        var unitOnlyJk = new Jurnal2RLType(ctx.Unit, new JkReff(string.Empty, string.Empty));

        var details = new List<Jurnal2RoType>();
        var noUrut = 1;

        var xBiayaTambah = AppendBiayaTambahan(ctx, unitJk, details, ref noUrut);
        var xPembayaran = AppendPembayaran(ctx, tglKeluarStr, unitJk, details, ref noUrut);
        var xPiutangLunas = AppendPelunasanPiutang(ctx, unitOnlyJk, details, ref noUrut);
        AppendPembalikPpdp(ctx, kodeReg, tglMasukStr, unitOnlyJk, xPembayaran, xBiayaTambah, xPiutangLunas, details, ref noUrut);

        return new JurnalType(
            kodeJurnal,
            ctx.TglJamKeluar,
            auditInfo,
            keterangan,
            regReff,
            pasienReff,
            details);
    }

    private static decimal AppendBiayaTambahan(
        JurnalRoContext ctx,
        Jurnal2RLType unitJk,
        List<Jurnal2RoType> details,
        ref int noUrut)
    {
        var b = ctx.BiayaTambahan;
        var coa = ctx.CoaParams;
        const string uraian = "Pendapatan\r\nREGISTRASI KELUAR";

        var components = new (decimal Nilai, string ReffBl, string RekConfig, string RekFallback)[]
        {
            (b.BiayaAdministrasi, b.ReffBlAdmin, coa.RekBiayaAdministrasi, FallbackRekAdm),
            (b.BiayaMeterai, b.ReffBlMaterai, coa.RekBiayaMaterai, FallbackRekMeterai),
            (b.BiayaPembulatanJasa, b.ReffBlBulatJasa, coa.RekBiayaPembulatan, FallbackRekBulatJasa),
            (b.BiayaPembulatanObat, b.ReffBlBulatObat, coa.RekBiayaPembulatan, FallbackRekBulatObat)
        };

        var xBiayaTambah = 0m;
        foreach (var item in components)
        {
            if (item.Nilai == 0m || !string.IsNullOrWhiteSpace(item.ReffBl))
                continue;

            var rek = ResolveCoa(item.RekConfig, item.RekFallback);
            details.Add(Jurnal2RoType.Create(
                noUrut++,
                new Jurnal2NilaiType(rek, uraian, 0m, item.Nilai),
                unitJk,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                0m,
                0m));

            xBiayaTambah += item.Nilai;
        }

        return xBiayaTambah;
    }

    private static decimal AppendPembayaran(
        JurnalRoContext ctx,
        string tglKeluarStr,
        Jurnal2RLType unitJk,
        List<Jurnal2RoType> details,
        ref int noUrut)
    {
        var totalVoucher = ctx.ListAlokasi
            .Where(x => string.Equals(x.KodeBayar, "BYVCH", StringComparison.OrdinalIgnoreCase))
            .Sum(x => x.NilaiJasa + x.NilaiObat);

        var xPembayaran = 0m;

        foreach (var item in ctx.ListAlokasi)
        {
            var (xNilaiDebet, xKetRegKeluar, xJaminan, xNilaiJasa, xNilaiObat) =
                ResolveAlokasiLine(ctx, item, totalVoucher);

            if (xNilaiDebet == 0m)
                continue;

            var rek = ResolveCoa(item.KodeRek, FallbackRekPembayaran);
            var uraian = xKetRegKeluar == "Piutang Pasien Pulang"
                ? FormatPiutangUraian(item.NilaiJasa, item.NilaiObat)
                : $"{xKetRegKeluar}\r\nREGISTRASI KELUAR";

            details.Add(Jurnal2RoType.Create(
                noUrut++,
                new Jurnal2NilaiType(rek, uraian, xNilaiDebet, 0m),
                unitJk,
                ctx.KodePegawaiKasir,
                xJaminan,
                tglKeluarStr,
                ctx.KodePiutangTipe,
                string.Empty,
                string.Empty,
                xNilaiJasa,
                xNilaiObat));

            xPembayaran += xNilaiDebet;
        }

        return xPembayaran;
    }

    private static (decimal NilaiDebet, string KetRegKeluar, string Jaminan, decimal NilaiJasa, decimal NilaiObat)
        ResolveAlokasiLine(JurnalRoContext ctx, JurnalRoAlokasiItem item, decimal totalVoucher)
    {
        if (!string.IsNullOrWhiteSpace(item.KodeJaminan))
        {
            var jaminan = $"JAMINAN{item.KodeJaminan}";
            var nilaiDebet = item.NilaiJasa + item.NilaiObat;
            if (item.IsKasBank)
                return (nilaiDebet, "Setoran/Transfer Bank", jaminan, 0m, 0m);

            return (nilaiDebet, "Piutang Pasien Pulang", jaminan, item.NilaiJasa, item.NilaiObat);
        }

        if (string.Equals(item.KodeBayar, "BYPRI", StringComparison.OrdinalIgnoreCase))
        {
            var nilaiDebet = CalculateBypriDebet(
                item.NilaiJasa + item.NilaiObat,
                ctx.NilaiHutangLalu,
                ctx.NilaiPelunasanHutangRegLama);

            return (nilaiDebet, "Piutang Pasien Pulang", "JAMINAN000", ctx.BypriNilaiJasa, ctx.BypriNilaiObat);
        }

        return item.KodeBayar.ToUpperInvariant() switch
        {
            "BYKAS" => (item.NilaiJasa + item.NilaiObat, "Pembayaran Tunai Kasir Perantara", string.Empty, 0m, 0m),
            "BYDPU" => (item.NilaiJasa + item.NilaiObat + totalVoucher, "Deposit", string.Empty, 0m, 0m),
            "BYDPK" => (item.NilaiJasa + item.NilaiObat, "Deposit", string.Empty, 0m, 0m),
            "BYVCH" => (0m, string.Empty, string.Empty, 0m, 0m),
            _ => (0m, string.Empty, string.Empty, 0m, 0m)
        };
    }

    private static decimal CalculateBypriDebet(
        decimal nilaiAwal,
        decimal nilaiHutangLalu,
        decimal nilaiPelunasanHutangRegLama)
    {
        if (nilaiAwal == nilaiHutangLalu)
            return 0m;

        var sisaHutangLalu = nilaiHutangLalu != 0m
            ? nilaiHutangLalu - nilaiPelunasanHutangRegLama
            : 0m;

        return sisaHutangLalu > nilaiAwal
            ? nilaiAwal
            : nilaiAwal - sisaHutangLalu;
    }

    private static decimal AppendPelunasanPiutang(
        JurnalRoContext ctx,
        Jurnal2RLType unitOnlyJk,
        List<Jurnal2RoType> details,
        ref int noUrut)
    {
        var xPiutangLunas = 0m;
        foreach (var item in ctx.ListPelunasan)
        {
            if (item.NilaiLunas == 0m)
                continue;

            details.Add(Jurnal2RoType.Create(
                noUrut++,
                new Jurnal2NilaiType(item.KodeRekPiutang, "Pelunasan Piutang\r\nREGISTRASI KELUAR", 0m, item.NilaiLunas),
                unitOnlyJk,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                item.KodePiutang,
                item.KodeRegLama,
                0m,
                0m));

            xPiutangLunas += item.NilaiLunas;
        }

        return xPiutangLunas;
    }

    private static void AppendPembalikPpdp(
        JurnalRoContext ctx,
        string kodeReg,
        string tglMasukStr,
        Jurnal2RLType unitOnlyJk,
        decimal xPembayaran,
        decimal xBiayaTambah,
        decimal xPiutangLunas,
        List<Jurnal2RoType> details,
        ref int noUrut)
    {
        var nilaiPpdp = xPembayaran - xBiayaTambah - xPiutangLunas;
        if (nilaiPpdp == 0m)
            return;

        var rekPpdp = ResolveCoa(ctx.CoaParams.KdRekPpdp, FallbackRekPpdp);
        var ketTambahan = $"{ctx.NamaPasien}\r\n{tglMasukStr}";

        details.Add(Jurnal2RoType.Create(
            noUrut++,
            new Jurnal2NilaiType(rekPpdp, "Piutang Pasien Dalam Perawatan\r\nREGISTRASI KELUAR", 0m, nilaiPpdp),
            unitOnlyJk,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            kodeReg,
            ketTambahan,
            0m,
            0m));
    }

    private static string FormatPiutangUraian(decimal nilaiJasa, decimal nilaiObat)
    {
        var jasaStr = nilaiJasa.ToString("#,##0.00", CultureInfo.InvariantCulture).PadLeft(13);
        var obatStr = nilaiObat.ToString("#,##0.00", CultureInfo.InvariantCulture).PadLeft(13);
        return $"Piutang Pasien Pulang\r\nJASA PELAYANAN : {jasaStr}\r\nOBAT           : {obatStr}\r\n";
    }

    private static string ResolveCoa(string? configured, string fallback)
        => string.IsNullOrWhiteSpace(configured) ? fallback : configured;

    private static string Right8(string value)
        => value.Length >= 8 ? value[^8..] : value.PadLeft(8, '0');
}
