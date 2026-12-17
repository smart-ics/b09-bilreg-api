using Bilreg.Domain.AccountingContext.UnitFeature;

namespace Bilreg.Domain.AccountingContext.JurnalFeature;

/// <summary>
/// Snapshot data input murni untuk pembentukan Jurnal Registrasi Keluar (RO).
/// </summary>
public record JurnalRoContext(
    string RegId,
    string PasienId,
    string NamaPasien,
    DateOnly TglMasuk,
    DateTime TglJamKeluar,
    string PetugasId,
    string KodePegawaiKasir,
    UnitReff Unit,
    JkReff Jk,
    string KodePiutangTipe,
    JurnalRoCoaParams CoaParams,
    JurnalRoBiayaTambahan BiayaTambahan,
    IReadOnlyList<JurnalRoAlokasiItem> ListAlokasi,
    decimal BypriNilaiJasa,
    decimal BypriNilaiObat,
    decimal NilaiHutangLalu,
    decimal NilaiPelunasanHutangRegLama,
    IReadOnlyList<JurnalRoPelunasanItem> ListPelunasan);

/// <summary>
/// Biaya tambahan dan pembulatan registrasi keluar beserta referensi BL (ta_reg_trs_ref).
/// </summary>
public record JurnalRoBiayaTambahan(
    decimal BiayaAdministrasi,
    string ReffBlAdmin,
    decimal BiayaMeterai,
    string ReffBlMaterai,
    decimal BiayaPembulatanJasa,
    string ReffBlBulatJasa,
    decimal BiayaPembulatanObat,
    string ReffBlBulatObat);

/// <summary>
/// Baris alokasi cara bayar dari ta_registrasi3 beserta resolusi jaminan dan tipe rekening.
/// </summary>
public record JurnalRoAlokasiItem(
    string KodeBayar,
    string KodeRek,
    decimal NilaiJasa,
    decimal NilaiObat,
    string KodeJaminan,
    bool IsKasBank);

/// <summary>
/// Rincian pelunasan piutang pribadi kunjungan sebelumnya untuk registrasi keluar.
/// </summary>
public record JurnalRoPelunasanItem(
    string KodePiutang,
    string KodeRegLama,
    string KodeRekPiutang,
    decimal NilaiLunas);

/// <summary>
/// Konfigurasi kode rekening standar untuk jurnal RO.
/// </summary>
public record JurnalRoCoaParams(
    string RekBiayaAdministrasi,
    string RekBiayaMaterai,
    string RekBiayaPembulatan,
    string KdRekPpdp);
