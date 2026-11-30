using Bilreg.Application.BrmContext.BrmMasterFeature;
using MediatR;

namespace Bilreg.Application.BrmContext.MorbiditasFeature;

public record CreateMorbiditasCommand(string RegId, string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDischargeCommand(
    string RegId,
    string KeadaanKeluarDkId,
    string CaraKeluarDkId,
    string AlasanPulangPaksaId,
    string DiagSebabMatiId,
    string RujukanId,
    string AlasanDirujuk,
    string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasProcedureCommand(
    string RegId,
    string SmfId,
    string DokterPertamaId,
    string DokterKeduaId,
    string OperasiDateTime,
    string ProcedureNote,
    string InfectiousId,
    string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasAdditionalCareCommand(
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
    string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasMaternalCommand(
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
    string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasNeonatalCommand(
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
    string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record SetMorbiditasLayananCommand(string RegId, string LayananId)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagRegulerCommand(string RegId, string IcdCode)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagRegulerDetailSiteCommand(string RegId, string IcdCode, int DetailSiteNo)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagKecelakaanCommand(
    string RegId,
    string IcdCode,
    int DetailSiteNo,
    string IcdSebabCelakaCode,
    int SebabCelakaDetailSiteNo)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagNeoplasmaCommand(string RegId, string IcdCode, string NeoplasmaCode)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagDaggerCommand(string RegId, string IcdCode, string AsterixCode)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagDaggerOptionalCommand(string RegId, string IcdCode, string DaggerOptionalCode)
    : IRequest<BrmGatewayResult<string>>;

public record AddMorbiditasDiagKetunaanCommand(string RegId, string IcdCode)
    : IRequest<BrmGatewayResult<string>>;

public record DeleteMorbiditasDiagCommand(string RegId, string IcdCode)
    : IRequest<BrmGatewayResult<string>>;

public record SetMorbiditasDiagUrutCommand(string RegId, string IcdCode, int NoUrut)
    : IRequest<BrmGatewayResult<string>>;

public record VerifyMorbiditasCommand(string RegId, string UserId)
    : IRequest<BrmGatewayResult<string>>;

public record UnlockMorbiditasCommand(string RegId, string UserId, string UnlockReason)
    : IRequest<BrmGatewayResult<string>>;

public class MorbiditasCommandHandlers(IMorbiditasEmrGateway gateway)
    : IRequestHandler<CreateMorbiditasCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDischargeCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasProcedureCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasAdditionalCareCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasMaternalCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasNeonatalCommand, BrmGatewayResult<string>>,
      IRequestHandler<SetMorbiditasLayananCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagRegulerCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagRegulerDetailSiteCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagKecelakaanCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagNeoplasmaCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagDaggerCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagDaggerOptionalCommand, BrmGatewayResult<string>>,
      IRequestHandler<AddMorbiditasDiagKetunaanCommand, BrmGatewayResult<string>>,
      IRequestHandler<DeleteMorbiditasDiagCommand, BrmGatewayResult<string>>,
      IRequestHandler<SetMorbiditasDiagUrutCommand, BrmGatewayResult<string>>,
      IRequestHandler<VerifyMorbiditasCommand, BrmGatewayResult<string>>,
      IRequestHandler<UnlockMorbiditasCommand, BrmGatewayResult<string>>
{
    public Task<BrmGatewayResult<string>> Handle(CreateMorbiditasCommand r, CancellationToken ct)
        => gateway.Create(new BrmMorbiditasCreateRequest(r.RegId, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDischargeCommand r, CancellationToken ct)
        => gateway.AddDischarge(new BrmMorbiditasDischargeRequest(
            r.RegId, r.KeadaanKeluarDkId, r.CaraKeluarDkId, r.AlasanPulangPaksaId,
            r.DiagSebabMatiId, r.RujukanId, r.AlasanDirujuk, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasProcedureCommand r, CancellationToken ct)
        => gateway.AddProcedure(new BrmMorbiditasProcedureRequest(
            r.RegId, r.SmfId, r.DokterPertamaId, r.DokterKeduaId,
            r.OperasiDateTime, r.ProcedureNote, r.InfectiousId, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasAdditionalCareCommand r, CancellationToken ct)
        => gateway.AddAdditionalCare(new BrmMorbiditasAdditionalCareRequest(
            r.RegId, r.TransfusiDarah, r.LayananDkRanapId, r.JenisLayananDaruratId, r.TriageAts,
            r.IsPasienLuka, r.IsFalseEmergency, r.IsPemeriksaanIbuHamilRajal, r.UsiaGestasi,
            r.HplDateYmd, r.AnakKe, r.IsNifas, r.IsVitAGiven, r.IsRisikoBayiPrematur,
            r.IsAntenatalKortikosteroidGiven, r.IsResusitasi, r.Visum, r.IsRadioterapiNuklir, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasMaternalCommand r, CancellationToken ct)
        => gateway.AddMaternal(new BrmMorbiditasMaternalRequest(
            r.RegId, r.TempatLahirDkId, r.CaraLahirDkId, r.PembantuPersalinanDkId,
            r.SebabAbortusDkId, r.MasaGestasi, r.KelahiranKe, r.JumlahAntenatalCare,
            r.NamaSuami, r.TglMelahirkanBeforeYmd, r.TglMelahirkanNowYmd, r.JumlahBayi,
            r.JumlahLahirHidup, r.JumlahLahirMati, r.JumlahAbortus, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasNeonatalCommand r, CancellationToken ct)
        => gateway.AddNeonatal(new BrmMorbiditasNeonatalRequest(
            r.RegId, r.MasaGestasi, r.KelahiranKe, r.BeratLahir, r.PanjangLahir,
            r.LingkarKepala, r.TglJamLahir, r.KeadaanLahirDkId, r.JenisLahirKembarDkId,
            r.TempatLahirDkId, r.PeriodeBayiMatiDkId, r.SebabMatiId, r.IsImd, r.IsVitKGiven,
            r.IsHbGiven, r.IsMetodeKangguruGiven, r.IsHipertiroidKongenitalGiven, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(SetMorbiditasLayananCommand r, CancellationToken ct)
        => gateway.SetLayanan(new BrmMorbiditasSetLayananRequest(r.RegId, r.LayananId), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagRegulerCommand r, CancellationToken ct)
        => gateway.AddDiagReguler(new BrmMorbiditasAddDiagRegulerRequest(r.RegId, r.IcdCode), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagRegulerDetailSiteCommand r, CancellationToken ct)
        => gateway.AddDiagRegulerDetailSite(new BrmMorbiditasAddDiagRegulerDetailSiteRequest(r.RegId, r.IcdCode, r.DetailSiteNo), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagKecelakaanCommand r, CancellationToken ct)
        => gateway.AddDiagKecelakaan(new BrmMorbiditasAddDiagKecelakaanRequest(
            r.RegId, r.IcdCode, r.DetailSiteNo, r.IcdSebabCelakaCode, r.SebabCelakaDetailSiteNo), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagNeoplasmaCommand r, CancellationToken ct)
        => gateway.AddDiagNeoplasma(new BrmMorbiditasAddDiagNeoplasmaRequest(r.RegId, r.IcdCode, r.NeoplasmaCode), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagDaggerCommand r, CancellationToken ct)
        => gateway.AddDiagDagger(new BrmMorbiditasAddDiagDaggerRequest(r.RegId, r.IcdCode, r.AsterixCode), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagDaggerOptionalCommand r, CancellationToken ct)
        => gateway.AddDiagDaggerOptional(new BrmMorbiditasAddDiagDaggerOptionalRequest(r.RegId, r.IcdCode, r.DaggerOptionalCode), ct);

    public Task<BrmGatewayResult<string>> Handle(AddMorbiditasDiagKetunaanCommand r, CancellationToken ct)
        => gateway.AddDiagKetunaan(new BrmMorbiditasAddDiagKetunaanRequest(r.RegId, r.IcdCode), ct);

    public Task<BrmGatewayResult<string>> Handle(DeleteMorbiditasDiagCommand r, CancellationToken ct)
        => gateway.DeleteDiag(new BrmMorbiditasDeleteDiagRequest(r.RegId, r.IcdCode), ct);

    public Task<BrmGatewayResult<string>> Handle(SetMorbiditasDiagUrutCommand r, CancellationToken ct)
        => gateway.SetDiagUrut(new BrmMorbiditasDiagSetUrutRequest(r.RegId, r.IcdCode, r.NoUrut), ct);

    public Task<BrmGatewayResult<string>> Handle(VerifyMorbiditasCommand r, CancellationToken ct)
        => gateway.Verify(new BrmMorbiditasVerifyRequest(r.RegId, r.UserId), ct);

    public Task<BrmGatewayResult<string>> Handle(UnlockMorbiditasCommand r, CancellationToken ct)
        => gateway.Unlock(new BrmMorbiditasUnlockRequest(r.RegId, r.UserId, r.UnlockReason), ct);
}
