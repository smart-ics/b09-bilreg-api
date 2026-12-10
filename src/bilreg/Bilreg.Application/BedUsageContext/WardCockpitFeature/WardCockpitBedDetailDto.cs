namespace Bilreg.Application.BedUsageContext.WardCockpitFeature;

public record WardCockpitBedDetailDto(
    WardCockpitBedDetailBedInfoDto BedInfo,
    WardCockpitBedDetailOccupancyDto? Occupancy,
    IEnumerable<WardCockpitBedDetailTindakanDto> TabTindakan,
    WardCockpitBedDetailRoomChargeDto? TabRoomCharge,
    IEnumerable<WardCockpitBedDetailRiwayatMutasiDto> TabRiwayatMutasi
);

public record WardCockpitBedDetailBedInfoDto(
    string BedId,
    string BedCode,
    string RoomName,
    string KelasKamar,
    string LayananId = "",
    string BangsalId = "",
    string KelasId = ""
);

public record WardCockpitBedDetailOccupancyDto(
    string PakaiBedId,
    string RegId,
    WardCockpitBedDetailPatientDto Patient,
    WardCockpitBedDetailPenjaminDto Penjamin,
    WardCockpitBedDetailDpjpDto Dpjp,
    DateTime CheckInTime,
    int LosDays,
    string BillingKelas,
    bool IsRawatGabung = false,
    string? BabyName = null,
    string? BabyRegId = null,
    string? BabyMrNo = null,
    string? KdJenisInap = null,
    string? BabyDpjpName = null,
    string? BabyDpjpId = null,
    string LayananId = "",
    string KelasId = "",
    string TipeTarifId = "UM"
);

public record WardCockpitBedDetailPatientDto(
    string MrNo,
    string NamaPasien,
    string Gender,
    string TglLahir,
    string Umur
);

public record WardCockpitBedDetailPenjaminDto(
    string TipeJaminanId,
    string TipeJaminanName,
    string NoKartu
);

public record WardCockpitBedDetailDpjpDto(
    string DokterId,
    string DokterName
);

public record WardCockpitBedDetailTindakanDto(
    DateTime TglJam,
    string ItemTindakan,
    string Petugas,
    decimal Biaya,
    string TindakanId = "",
    bool HasJasaDokter = false,
    string RegId = "",
    bool IsBayi = false,
    string PakaiBedId = "",
    string LayananId = ""
);

public record WardCockpitBedDetailRoomChargeDto(
    decimal TarifPerHari,
    int AkumulasiHari,
    decimal EstimasiTotalSewa,
    string CutOffTime
);

public record WardCockpitBedDetailRiwayatMutasiDto(
    DateTime TglJam,
    string Kegiatan,
    string Petugas
);
