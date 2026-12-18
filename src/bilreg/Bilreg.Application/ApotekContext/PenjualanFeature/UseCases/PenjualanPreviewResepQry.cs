using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.TelaahResepFeature;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Application.SalesContext.ResepFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.TelaahResepFeature;
using Bilreg.Domain.SalesContext.ResepFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;

#region Query & Response DTOs

/// <summary>
/// Query preview tarif dan status Fornas untuk satu resep sebelum mengisi layar Input DU-Jual.
/// </summary>
public record PenjualanPreviewResepQry(string ResepId) : IRequest<PenjualanResepPreviewResponse>;

/// <summary>
/// Respons lengkap preview resep beserta konteks registrasi, telaah, antrean,
/// biaya jasa racik/tuslah (/r, /R), dan rincian harga/Fornas per item & komponen racikan.
/// </summary>
public record PenjualanResepPreviewResponse(
    string ResepId,
    DateTime TglJam,
    string RegId,
    string PasienId,
    string PasienName,
    string LayananId,
    string LayananName,
    string LayananStokId,
    string LayananStokName,
    string DokterId,
    string DokterName,
    string TipeJaminanId,
    string TipeJaminanName,
    string KelasId,
    bool IsRanap,
    string TipeBarangId,
    string TipeBarangName,
    string UrgenitasId,
    string UrgenitasName,
    bool IsCito,
    int Iter,
    string Description,
    // Status Telaah Klinis
    string TelaahResepId,
    int? TelaahStatus,
    string TelaahStatusDesc,
    string PharmacistId,
    DateTime? TelaahStartedAt,
    DateTime? TelaahCompletedAt,
    bool CanEstablishSalesOrder,
    // Status Tiket Antrean
    string AntrianId,
    int NoUrut,
    bool PasienHadir,
    DateTime? PasienHadirAt,
    // Status Penagihan
    bool IsBilled,
    // Tarif Jasa Farmasi
    decimal BiayaPerObat_r,
    decimal BiayaPerResep_R,
    // Daftar Rincian Obat
    IReadOnlyList<PenjualanResepPreviewItemResponse> Items
);

/// <summary>
/// Baris item obat pada preview resep dengan harga satuan, diskon, /r, /R, dan status Fornas.
/// <see cref="HargaSatuan"/> bernilai <c>null</c> bila HNA/tarif tidak tersedia.
/// </summary>
public record PenjualanResepPreviewItemResponse(
    int NoUrut,
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    decimal Qty,
    int Iter,
    string Signa,
    bool IsRacik,
    int? Disposition,
    string DispositionDesc,
    string AcceptedBrgId,
    string AcceptedBrgName,
    decimal AcceptedQty,
    string Reason,
    decimal? HargaSatuan,
    decimal DiskonPersen,
    decimal BiayaPerObat_r,
    decimal BiayaPerResep_R,
    bool IsFornas,
    IReadOnlyList<PenjualanResepPreviewRacikComponentResponse> ListItemRacik
);

/// <summary>
/// Baris komponen bahan racikan pada preview resep dengan harga satuan dan status Fornas.
/// </summary>
public record PenjualanResepPreviewRacikComponentResponse(
    int NoUrut,
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    decimal Qty,
    decimal Dosis,
    string DosisTxt,
    decimal? HargaSatuan,
    decimal DiskonPersen,
    decimal BiayaPerObat_r,
    bool IsFornas
);

#endregion

#region Query Handler

/// <summary>
/// Handler untuk <see cref="PenjualanPreviewResepQry"/>.
/// Menghitung harga satuan real dari <see cref="ITrkTarifPricingPort"/> dan status Fornas
/// dari <see cref="IFornasCheckPort"/> untuk setiap item & komponen racikan.
/// </summary>
public class PenjualanPreviewResepHandler : IRequestHandler<PenjualanPreviewResepQry, PenjualanResepPreviewResponse>
{
    private readonly IResepRepo _resepRepo;
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly ITelaahResepRepo _telaahRepo;
    private readonly IPharmacyQueueMappingRepo _mappingRepo;
    private readonly IRegRepo _regRepo;
    private readonly ITrkTarifPricingPort _pricingPort;
    private readonly IFornasCheckPort _fornasCheckPort;
    private readonly ITglJamProvider? _tglJamProvider;

    public PenjualanPreviewResepHandler(
        IResepRepo resepRepo,
        IPenjualanRepo penjualanRepo,
        ITelaahResepRepo telaahRepo,
        IPharmacyQueueMappingRepo mappingRepo,
        IRegRepo regRepo,
        ITrkTarifPricingPort pricingPort,
        IFornasCheckPort? fornasCheckPort = null,
        ITglJamProvider? tglJamProvider = null)
    {
        _resepRepo = resepRepo;
        _penjualanRepo = penjualanRepo;
        _telaahRepo = telaahRepo;
        _mappingRepo = mappingRepo;
        _regRepo = regRepo;
        _pricingPort = pricingPort;
        _fornasCheckPort = fornasCheckPort ?? new DefaultFornasCheckPort();
        _tglJamProvider = tglJamProvider;
    }

    public Task<PenjualanResepPreviewResponse> Handle(PenjualanPreviewResepQry request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.ResepId, nameof(request.ResepId));

        var resepOpt = _resepRepo.LoadEntity(ResepModel.Key(request.ResepId));
        if (!resepOpt.HasValue)
            throw new KeyNotFoundException($"Resep '{request.ResepId}' tidak ditemukan.");

        var resep = resepOpt.Value;
        var regId = resep.Register.RegId ?? string.Empty;

        RegModel? regModel = null;
        if (!string.IsNullOrWhiteSpace(regId) && regId != "-")
        {
            var regOpt = _regRepo.LoadEntity(RegModel.Key(regId));
            if (regOpt.HasValue)
                regModel = regOpt.Value;
        }

        var tipeJaminanId = !string.IsNullOrWhiteSpace(regModel?.TipeJaminan?.TipeJaminanId)
            ? regModel.TipeJaminan.TipeJaminanId
            : "00000";
        var tipeJaminanName = !string.IsNullOrWhiteSpace(regModel?.TipeJaminan?.TipeJaminanName)
            ? regModel.TipeJaminan.TipeJaminanName
            : "Umum";
        var kelasId = !string.IsNullOrWhiteSpace(regModel?.Kelas?.KelasId)
            ? regModel.Kelas.KelasId
            : "3";
        var isRanap = regModel != null && regModel.JenisReg is JenisRegEnum.RegInap or JenisRegEnum.ExternalInap;

        var isBilled = _penjualanRepo.ListByResep(resep.ResepId).Any(x => !x.IsVoid);

        string telaahResepId = "";
        int? telaahStatus = null;
        string telaahStatusDesc = "Belum Ditelaah";
        string pharmacistId = "";
        DateTime? telaahStartedAt = null;
        DateTime? telaahCompletedAt = null;
        bool canEstablishSalesOrder = false;

        var telaahOpt = _telaahRepo.LoadByResep(resep.ResepId);
        var telaahModel = telaahOpt.HasValue ? telaahOpt.Value : null;
        if (telaahModel is not null)
        {
            telaahResepId = telaahModel.TelaahResepId;
            telaahStatus = (int)telaahModel.TelaahStatus;
            pharmacistId = telaahModel.PharmacistId;
            telaahStartedAt = telaahModel.StartedAt != default && telaahModel.StartedAt != new DateTime(3000, 1, 1)
                ? telaahModel.StartedAt
                : null;
            telaahCompletedAt = telaahModel.CompletedAt != default && telaahModel.CompletedAt != new DateTime(3000, 1, 1)
                ? telaahModel.CompletedAt
                : null;
            canEstablishSalesOrder = telaahModel.CanEstablishSalesOrder;
            telaahStatusDesc = telaahModel.TelaahStatus switch
            {
                TelaahStatusEnum.Available => "Tersedia / Menunggu Telaah",
                TelaahStatusEnum.UnderReview => "Sedang Ditelaah",
                TelaahStatusEnum.Approved => "Disetujui",
                TelaahStatusEnum.PartiallyApproved => "Disetujui Sebagian",
                TelaahStatusEnum.Rejected => "Ditolak",
                _ => telaahModel.TelaahStatus.ToString()
            };
        }

        string antrianId = "";
        int noUrut = 0;
        bool pasienHadir = false;
        DateTime? pasienHadirAt = null;

        var mappingOpt = _mappingRepo.GetByDemand(QueueDemandKindEnum.Resep, resep.ResepId);
        if (!mappingOpt.HasValue)
            mappingOpt = _mappingRepo.GetByDemand(QueueDemandKindEnum.ResepKerja, resep.ResepId);
        if (mappingOpt.HasValue)
        {
            var mapping = mappingOpt.Value;
            antrianId = mapping.AntrianId;
            noUrut = mapping.NoUrut;
            pasienHadir = mapping.PasienHadir;
            pasienHadirAt = mapping.PasienHadirAt != default && mapping.PasienHadirAt != new DateTime(3000, 1, 1)
                ? mapping.PasienHadirAt
                : null;
        }

        bool isCito = false;
        if (resep.Urgenitas is not null)
        {
            isCito = resep.Urgenitas.UrgenitasName.Contains("CITO", StringComparison.OrdinalIgnoreCase)
                || string.Equals(resep.Urgenitas.UrgenitasId, "CITO", StringComparison.OrdinalIgnoreCase)
                || string.Equals(resep.Urgenitas.UrgenitasId, "1", StringComparison.OrdinalIgnoreCase);
        }

        var trsDate = _tglJamProvider?.Now ?? DateTime.Now;
        var headerBiayaPerResepR = ResolveBiayaPerResepR(tipeJaminanId, isRanap);
        var items = new List<PenjualanResepPreviewItemResponse>();

        foreach (var obat in resep.ListObat)
        {
            int? disposition = null;
            string dispositionDesc = "";
            string acceptedBrgId = obat.Brg.BrgId;
            string acceptedBrgName = obat.Brg.BrgName;
            decimal acceptedQty = obat.Qty;
            string reason = "";

            if (telaahModel != null)
            {
                var telaahItem = telaahModel.Items.FirstOrDefault(x => x.ItemNo == obat.NoUrut);
                if (telaahItem != null)
                {
                    disposition = (int)telaahItem.Disposition;
                    dispositionDesc = telaahItem.Disposition.ToString();
                    acceptedBrgId = telaahItem.AcceptedBrgId;
                    acceptedBrgName = telaahItem.AcceptedBrgName;
                    acceptedQty = telaahItem.AcceptedQty;
                    reason = telaahItem.Reason;
                }
            }

            var satuanId = obat.Satuan?.SatuanId ?? string.Empty;
            var satuanName = obat.Satuan?.SatuanName ?? string.Empty;

            if (obat.IsRacik)
            {
                var components = new List<PenjualanResepPreviewRacikComponentResponse>();
                foreach (var comp in obat.ListItemRacik.OrderBy(x => x.NoUrut))
                {
                    var compSatuanId = comp.Satuan?.SatuanId ?? string.Empty;
                    var compSatuanName = comp.Satuan?.SatuanName ?? string.Empty;
                    var compPricing = TryCalculatePrice(
                        comp.Brg.BrgId,
                        tipeJaminanId,
                        trsDate,
                        comp.Qty > 0 ? comp.Qty : 1m,
                        compSatuanId,
                        isRanap);
                    var compIsFornas = IsFornasSafe(regId, comp.Brg.BrgId);

                    components.Add(new PenjualanResepPreviewRacikComponentResponse(
                        NoUrut: comp.NoUrut,
                        BrgId: comp.Brg.BrgId,
                        BrgName: comp.Brg.BrgName,
                        SatuanId: compSatuanId,
                        SatuanName: compSatuanName,
                        Qty: comp.Qty,
                        Dosis: comp.Dosis,
                        DosisTxt: comp.DosisTxt,
                        HargaSatuan: compPricing?.HargaSatuan,
                        DiskonPersen: compPricing?.DiskonPersen ?? 0m,
                        BiayaPerObat_r: compPricing?.BiayaPerObat_r ?? 0m,
                        IsFornas: compIsFornas));
                }

                var racikIsFornas = components.Count > 0
                    ? components.All(c => c.IsFornas)
                    : IsFornasSafe(regId, acceptedBrgId);

                items.Add(new PenjualanResepPreviewItemResponse(
                    NoUrut: obat.NoUrut,
                    BrgId: obat.Brg.BrgId,
                    BrgName: obat.Brg.BrgName,
                    SatuanId: satuanId,
                    SatuanName: satuanName,
                    Qty: obat.Qty,
                    Iter: obat.Iter,
                    Signa: obat.Etiket?.Signa ?? string.Empty,
                    IsRacik: true,
                    Disposition: disposition,
                    DispositionDesc: dispositionDesc,
                    AcceptedBrgId: acceptedBrgId,
                    AcceptedBrgName: acceptedBrgName,
                    AcceptedQty: acceptedQty,
                    Reason: reason,
                    HargaSatuan: null,
                    DiskonPersen: 0m,
                    BiayaPerObat_r: 0m,
                    BiayaPerResep_R: headerBiayaPerResepR,
                    IsFornas: racikIsFornas,
                    ListItemRacik: components));
            }
            else
            {
                var pricing = TryCalculatePrice(
                    acceptedBrgId,
                    tipeJaminanId,
                    trsDate,
                    acceptedQty > 0 ? acceptedQty : 1m,
                    satuanId,
                    isRanap);
                var isFornas = IsFornasSafe(regId, acceptedBrgId);

                items.Add(new PenjualanResepPreviewItemResponse(
                    NoUrut: obat.NoUrut,
                    BrgId: obat.Brg.BrgId,
                    BrgName: obat.Brg.BrgName,
                    SatuanId: satuanId,
                    SatuanName: satuanName,
                    Qty: obat.Qty,
                    Iter: obat.Iter,
                    Signa: obat.Etiket?.Signa ?? string.Empty,
                    IsRacik: false,
                    Disposition: disposition,
                    DispositionDesc: dispositionDesc,
                    AcceptedBrgId: acceptedBrgId,
                    AcceptedBrgName: acceptedBrgName,
                    AcceptedQty: acceptedQty,
                    Reason: reason,
                    HargaSatuan: pricing?.HargaSatuan,
                    DiskonPersen: pricing?.DiskonPersen ?? 0m,
                    BiayaPerObat_r: pricing?.BiayaPerObat_r ?? 0m,
                    BiayaPerResep_R: 0m,
                    IsFornas: isFornas,
                    ListItemRacik: Array.Empty<PenjualanResepPreviewRacikComponentResponse>()));
            }
        }

        var headerBiayaPerObatR = items
            .FirstOrDefault(x => !x.IsRacik && x.HargaSatuan.HasValue)
            ?.BiayaPerObat_r ?? 0m;

        return Task.FromResult(new PenjualanResepPreviewResponse(
            ResepId: resep.ResepId,
            TglJam: resep.AuditTrail.Created.Timestamp,
            RegId: regId,
            PasienId: resep.Register.PasienId ?? string.Empty,
            PasienName: resep.Register.PasienName ?? string.Empty,
            LayananId: resep.Layanan.LayananId ?? string.Empty,
            LayananName: resep.Layanan.LayananName ?? string.Empty,
            LayananStokId: resep.LayananStok?.LayananId ?? string.Empty,
            LayananStokName: resep.LayananStok?.LayananName ?? string.Empty,
            DokterId: resep.Dokter.DokterId ?? string.Empty,
            DokterName: resep.Dokter.DokterName ?? string.Empty,
            TipeJaminanId: tipeJaminanId,
            TipeJaminanName: tipeJaminanName,
            KelasId: kelasId,
            IsRanap: isRanap,
            TipeBarangId: resep.TipeBrg.TipeBrgId ?? string.Empty,
            TipeBarangName: resep.TipeBrg.TipeBrgName ?? string.Empty,
            UrgenitasId: resep.Urgenitas?.UrgenitasId ?? string.Empty,
            UrgenitasName: resep.Urgenitas?.UrgenitasName ?? string.Empty,
            IsCito: isCito,
            Iter: resep.Iter,
            Description: resep.Description ?? string.Empty,
            TelaahResepId: telaahResepId,
            TelaahStatus: telaahStatus,
            TelaahStatusDesc: telaahStatusDesc,
            PharmacistId: pharmacistId,
            TelaahStartedAt: telaahStartedAt,
            TelaahCompletedAt: telaahCompletedAt,
            CanEstablishSalesOrder: canEstablishSalesOrder,
            AntrianId: antrianId,
            NoUrut: noUrut,
            PasienHadir: pasienHadir,
            PasienHadirAt: pasienHadirAt,
            IsBilled: isBilled,
            BiayaPerObat_r: headerBiayaPerObatR,
            BiayaPerResep_R: headerBiayaPerResepR,
            Items: items));
    }

    private TrkTarifItemPricingResult? TryCalculatePrice(
        string brgId,
        string tipeJaminanId,
        DateTime transactionDate,
        decimal qty,
        string satuanId,
        bool isRanap)
    {
        try
        {
            return _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                BrgId: brgId,
                TipeJaminanId: tipeJaminanId,
                TransactionDate: transactionDate,
                Qty: qty,
                SatuanId: satuanId,
                IsRanap: isRanap));
        }
        catch (Exception ex) when (ex is HnaNotFoundException or KeyNotFoundException)
        {
            return null;
        }
    }

    private decimal ResolveBiayaPerResepR(string tipeJaminanId, bool isRanap)
    {
        try
        {
            return _pricingPort.GetBiayaPerResepR(tipeJaminanId, isRanap);
        }
        catch (Exception ex) when (ex is HnaNotFoundException or KeyNotFoundException)
        {
            return 0m;
        }
    }

    private bool IsFornasSafe(string regId, string brgId)
    {
        if (string.IsNullOrWhiteSpace(regId) || regId == "-")
            return true;

        return _fornasCheckPort.IsFornas(regId, brgId);
    }
}

#endregion
