namespace Bilreg.Application.BrmContext.MorbiditasFeature;

public record BrmMorbiditasCreateRequest(string RegId, string UserId);

public record BrmMorbiditasDischargeRequest(
    string RegId,
    string KeadaanKeluarDkId,
    string CaraKeluarDkId,
    string AlasanPulangPaksaId,
    string DiagSebabMatiId,
    string RujukanId,
    string AlasanDirujuk,
    string UserId);

public record BrmMorbiditasProcedureRequest(
    string RegId,
    string SmfId,
    string DokterPertamaId,
    string DokterKeduaId,
    string OperasiDateTime,
    string ProcedureNote,
    string InfectiousId,
    string UserId);

public record BrmMorbiditasAdditionalCareRequest(
    string RegId,
    decimal TransfusiDarah,
    string LayananDkRanapId,
    string JenisLayananDaruratId,
    string TriageAts,
    bool IsPasienLuka,
    bool IsFalseEmergency,
    bool IsPemeriksaanIbuHamilRajal,
    int UsiaGestasi,
    string HplDateYmd,
    int AnakKe,
    bool IsNifas,
    bool IsVitAGiven,
    bool IsRisikoBayiPrematur,
    bool IsAntenatalKortikosteroidGiven,
    bool IsResusitasi,
    string Visum,
    bool IsRadioterapiNuklir,
    string UserId);

public record BrmMorbiditasMaternalRequest(
    string RegId,
    string TempatLahirDkId,
    string CaraLahirDkId,
    string PembantuPersalinanDkId,
    string SebabAbortusDkId,
    int MasaGestasi,
    int KelahiranKe,
    int JumlahAntenatalCare,
    string NamaSuami,
    string TglMelahirkanBeforeYmd,
    string TglMelahirkanNowYmd,
    int JumlahBayi,
    int JumlahLahirHidup,
    int JumlahLahirMati,
    int JumlahAbortus,
    string UserId);

public record BrmMorbiditasNeonatalRequest(
    string RegId,
    int MasaGestasi,
    int KelahiranKe,
    decimal BeratLahir,
    decimal PanjangLahir,
    decimal LingkarKepala,
    string TglJamLahir,
    string KeadaanLahirDkId,
    string JenisLahirKembarDkId,
    string TempatLahirDkId,
    string PeriodeBayiMatiDkId,
    string SebabMatiId,
    bool IsImd,
    bool IsVitKGiven,
    bool IsHbGiven,
    bool IsMetodeKangguruGiven,
    bool IsHipertiroidKongenitalGiven,
    string UserId);

public record BrmMorbiditasSetLayananRequest(string RegId, string LayananId);

public record BrmMorbiditasAddDiagRegulerRequest(string RegId, string IcdCode);

public record BrmMorbiditasAddDiagRegulerDetailSiteRequest(string RegId, string IcdCode, int DetailSiteNo);

public record BrmMorbiditasAddDiagKecelakaanRequest(
    string RegId,
    string IcdCode,
    int DetailSiteNo,
    string IcdSebabCelakaCode,
    int SebabCelakaDetailSiteNo);

public record BrmMorbiditasAddDiagNeoplasmaRequest(string RegId, string IcdCode, string NeoplasmaCode);

public record BrmMorbiditasAddDiagDaggerRequest(string RegId, string IcdCode, string AsterixCode);

public record BrmMorbiditasAddDiagDaggerOptionalRequest(string RegId, string IcdCode, string DaggerOptionalCode);

public record BrmMorbiditasAddDiagKetunaanRequest(string RegId, string IcdCode);

public record BrmMorbiditasDeleteDiagRequest(string RegId, string IcdCode);

public record BrmMorbiditasDiagSetUrutRequest(string RegId, string IcdCode, int NoUrut);

public record BrmMorbiditasVerifyRequest(string RegId, string UserId);

public record BrmMorbiditasUnlockRequest(string RegId, string UserId, string UnlockReason);

public record BrmMorbiditasGetDto
{
    public string RegId { get; init; } = string.Empty;
    public string PasienId { get; init; } = string.Empty;
    public string PasienName { get; init; } = string.Empty;
    public string TglLahir { get; init; } = string.Empty;
    public string Gender { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Kota { get; init; } = string.Empty;

    public string TglMasuk { get; init; } = string.Empty;
    public string TglKeluar { get; init; } = string.Empty;
    public string RegJenis { get; init; } = string.Empty;

    public string TipeJaminanId { get; init; } = string.Empty;
    public string TipeJaminan { get; init; } = string.Empty;
    public string DokterId { get; init; } = string.Empty;
    public string DokterName { get; init; } = string.Empty;
    public string LayananId { get; init; } = string.Empty;
    public string LayananName { get; init; } = string.Empty;

    public string UserCreateId { get; init; } = string.Empty;
    public string TglJamCreate { get; init; } = string.Empty;
    public string UserModifyId { get; init; } = string.Empty;
    public string TglJamModify { get; init; } = string.Empty;

    public bool IsVerified { get; init; }
    public string UserVerifyId { get; init; } = string.Empty;
    public string TglJamVerify { get; init; } = string.Empty;
    public string UnlockReason { get; init; } = string.Empty;

    public BrmMorbiditasDischargeDto? Discharge { get; init; }
    public BrmMorbiditasClinicalProcedureDto? ClinicalProcedure { get; init; }
    public BrmMorbiditasAdditionalCareDto? AdditionalCare { get; init; }
    public BrmMorbiditasMaternalDto? Maternal { get; init; }
    public BrmMorbiditasNeonatalDto? Neonatal { get; init; }
    public IEnumerable<BrmMorbiditasDiagItemDto> DiagList { get; init; } = [];
}

public record BrmMorbiditasDischargeDto
{
    public string KeadaanKeluarDkId { get; init; } = string.Empty;
    public string KeadaanKeluarDkName { get; init; } = string.Empty;
    public string CaraKeluarDkId { get; init; } = string.Empty;
    public string CaraKeluarDkName { get; init; } = string.Empty;
    public string AlasanPulangPaksaId { get; init; } = string.Empty;
    public string AlasanPulangPaksaName { get; init; } = string.Empty;
    public string DiagSebabMatiId { get; init; } = string.Empty;
    public string DiagSebabMatiName { get; init; } = string.Empty;
    public string RujukanId { get; init; } = string.Empty;
    public string RujukanName { get; init; } = string.Empty;
    public string AlasanDirujuk { get; init; } = string.Empty;
}

public record BrmMorbiditasClinicalProcedureDto
{
    public string SmfId { get; init; } = string.Empty;
    public string SmfName { get; init; } = string.Empty;
    public string DokterPertamaId { get; init; } = string.Empty;
    public string DokterPertamaName { get; init; } = string.Empty;
    public string DokterKeduaId { get; init; } = string.Empty;
    public string DokterKeduaName { get; init; } = string.Empty;
    public string OperasiDateTime { get; init; } = string.Empty;
    public string ProcedureNote { get; init; } = string.Empty;
    public string InfectiousId { get; init; } = string.Empty;
    public string InfectiousName { get; init; } = string.Empty;
}

public record BrmMorbiditasAdditionalCareDto
{
    public decimal TransfusiDarah { get; init; }
    public string LayananDkRanapId { get; init; } = string.Empty;
    public string LayananDkRanapName { get; init; } = string.Empty;
    public string JenisLayananDaruratId { get; init; } = string.Empty;
    public string JenisLayananDaruratName { get; init; } = string.Empty;
    public string TriageAts { get; init; } = string.Empty;
    public bool IsPasienLuka { get; init; }
    public bool IsFalseEmergency { get; init; }
    public bool IsPemeriksaanIbuHamilRajal { get; init; }
    public int UsiaGestasi { get; init; }
    public string HplDateYmd { get; init; } = string.Empty;
    public int AnakKe { get; init; }
    public bool IsNifas { get; init; }
    public bool IsVitAGiven { get; init; }
    public bool IsRisikoBayiPrematur { get; init; }
    public bool IsAntenatalKortikosteroidGiven { get; init; }
    public bool IsResusitasi { get; init; }
    public string Visum { get; init; } = string.Empty;
    public bool IsRadioterapiNuklir { get; init; }
}

public record BrmMorbiditasMaternalDto
{
    public string TempatLahirDkId { get; init; } = string.Empty;
    public string TempatLahirDkName { get; init; } = string.Empty;
    public string CaraLahirDkId { get; init; } = string.Empty;
    public string CaraLahirDkName { get; init; } = string.Empty;
    public string PembantuPersalinanDkId { get; init; } = string.Empty;
    public string PembantuPersalinanDkName { get; init; } = string.Empty;
    public string SebabAbortusDkId { get; init; } = string.Empty;
    public string SebabAbortusDkName { get; init; } = string.Empty;
    public int MasaGestasi { get; init; }
    public int KelahiranKe { get; init; }
    public int JumlahAntenatalCare { get; init; }
    public string NamaSuami { get; init; } = string.Empty;
    public string TglMelahirkanBeforeYmd { get; init; } = string.Empty;
    public string TglMelahirkanNowYmd { get; init; } = string.Empty;
    public int JumlahBayi { get; init; }
    public int JumlahLahirHidup { get; init; }
    public int JumlahLahirMati { get; init; }
    public int JumlahAbortus { get; init; }
}

public record BrmMorbiditasNeonatalDto
{
    public int MasaGestasi { get; init; }
    public int KelahiranKe { get; init; }
    public decimal BeratLahir { get; init; }
    public decimal PanjangLahir { get; init; }
    public decimal LingkarKepala { get; init; }
    public string TglJamLahir { get; init; } = string.Empty;
    public string KeadaanLahirDkId { get; init; } = string.Empty;
    public string KeadaanLahirDkName { get; init; } = string.Empty;
    public string JenisLahirKembarDkId { get; init; } = string.Empty;
    public string JenisLahirKembarDkName { get; init; } = string.Empty;
    public string TempatLahirDkId { get; init; } = string.Empty;
    public string TempatLahirDkName { get; init; } = string.Empty;
    public string PeriodeBayiMatiDkId { get; init; } = string.Empty;
    public string PeriodeBayiMatiDkName { get; init; } = string.Empty;
    public string SebabMatiId { get; init; } = string.Empty;
    public string SebabMatiName { get; init; } = string.Empty;
    public bool IsImd { get; init; }
    public bool IsVitKGiven { get; init; }
    public bool IsHbGiven { get; init; }
    public bool IsMetodeKangguruGiven { get; init; }
    public bool IsHipertiroidKongenitalGiven { get; init; }
}

/// <summary>
/// Superset DTO untuk mendeserialisasi seluruh 7 varian polimorfik MorbidGetDiag* dari EMR25 API.
/// </summary>
public record BrmMorbiditasDiagItemDto
{
    public int NoUrut { get; init; }
    public bool IsUtama { get; init; }
    public string IcdCode { get; init; } = string.Empty;
    public string IcdName { get; init; } = string.Empty;
    public int IcdTypeId { get; init; }
    public string IcdTypeName { get; init; } = string.Empty;

    // RegulerDetailSite & Kecelakaan
    public string? DetailSite { get; init; }

    // Kecelakaan
    public string? SebabCelakaIcdCode { get; init; }
    public string? SebabCelakaIcdName { get; init; }
    public string? SebabCelakaDetailSite { get; init; }

    // Neoplasma
    public string? NeoplasmaCode { get; init; }
    public string? NeoplasmaName { get; init; }
    public string? NeoplasmaGroup { get; init; }

    // Dagger
    public string? AsterixIcdCode { get; init; }
    public string? AsterixIcdName { get; init; }

    // DaggerOptional
    public string? DaggerOptionalIcdCode { get; init; }
    public string? DaggerOptionalIcdName { get; init; }
}

public record BrmMorbiditasPasienListItemDto
{
    public string RegId { get; init; } = string.Empty;
    public string RegDate { get; init; } = string.Empty;
    public string RegOutDate { get; init; } = string.Empty;
    public string PasienId { get; init; } = string.Empty;
    public string PasienName { get; init; } = string.Empty;
    public string TipeJaminanId { get; init; } = string.Empty;
    public string TipeJaminanName { get; init; } = string.Empty;
    public string LayananId { get; init; } = string.Empty;
    public string LayananName { get; init; } = string.Empty;
    public string DokterId { get; init; } = string.Empty;
    public string DokterName { get; init; } = string.Empty;
    public string Keterangan { get; init; } = string.Empty;
}

public record BrmMorbiditasListItemDto
{
    public string RegId { get; init; } = string.Empty;
    public string RegDate { get; init; } = string.Empty;
    public string RegOutDate { get; init; } = string.Empty;
    public string RegJenis { get; init; } = string.Empty;
    public string PasienId { get; init; } = string.Empty;
    public string PasienName { get; init; } = string.Empty;
    public string TglLahir { get; init; } = string.Empty;
    public string Gender { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Kota { get; init; } = string.Empty;
    public string TipeJaminanId { get; init; } = string.Empty;
    public string TipeJaminanName { get; init; } = string.Empty;
    public string LayananId { get; init; } = string.Empty;
    public string LayananName { get; init; } = string.Empty;
    public string DokterId { get; init; } = string.Empty;
    public string DokterName { get; init; } = string.Empty;
}
