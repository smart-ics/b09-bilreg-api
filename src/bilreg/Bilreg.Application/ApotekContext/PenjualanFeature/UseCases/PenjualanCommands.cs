using System.Transactions;
using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.Shared;
using Bilreg.Application.ApotekContext.TelaahResepFeature;
using Bilreg.Application.ChargeContext.PricingBarangFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Application.SalesContext.ResepFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using Bilreg.Domain.ApotekContext.TelaahResepFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.SalesContext.ResepFeature;
using MediatR;
using Nuna.Lib.AutoNumberHelper;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;

#region Command DTOs

/// <summary>
/// Command penerbitan tagihan farmasi Jenis 1 berbasis E-Resep yang telah disetujui pada tahapan telaah resep.
/// Mendukung pemisahan otomatis tagihan multi-penjamin BPJS (Fornas vs Non-Fornas) menjadi 2 dokumen DU terpisah.
/// </summary>
public record PenjualanCreateFromTelaahCmd(
    string UserId,
    string ResepId,
    string? LayananId = null,
    string? TipeJaminanId = null,
    string? KelasId = null,
    DateTime? TransactionDate = null,
    bool? IsRanap = null,
    IReadOnlyList<string>? NonFornasBrgIds = null,
    string AntrianId = "",
    int NoUrut = 0,
    IReadOnlyList<PenjualanDirectItemInput>? Items = null,
    decimal DiskonLain = 0,
    decimal BiayaLain = 0,
    decimal Pembulatan = 0
) : IRequest<IReadOnlyList<string>>;

/// <summary>
/// Input baris komponen bahan untuk item racikan pada penjualan langsung (Jenis 2).
/// </summary>
public record PenjualanDirectRacikComponentInput(
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    decimal Qty,
    decimal? CustomHargaSatuan = null,
    decimal? CustomDiskon = null,
    decimal? CustomBiaya = null,
    decimal? CustomTaxProsen = null,
    string EtiketCatatan = "");

/// <summary>
/// Input baris item untuk penjualan langsung (Jenis 2).
/// </summary>
public record PenjualanDirectItemInput(
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    decimal Qty,
    decimal? CustomHargaSatuan = null,
    decimal? CustomDiskon = null,
    decimal? CustomBiaya = null,
    decimal? CustomTaxProsen = null,
    decimal? CustomFee = null,
    string Etiket = "",
    decimal EtiketQty = 0,
    decimal EtiketHari = 0,
    string EtiketKdPakai = "",
    string EtiketCatatan = "",
    bool IsRacik = false,
    bool IsKomponen = false,
    string RacikId = "",
    IReadOnlyList<PenjualanDirectRacikComponentInput>? RacikComponents = null);

/// <summary>
/// Command penerbitan tagihan farmasi Jenis 2 terikat nomor registrasi aktif tanpa e-resep.
/// </summary>
public record PenjualanCreateDirectCmd(
    string UserId,
    string RegId,
    string DokterId,
    string LayananId,
    IReadOnlyList<PenjualanDirectItemInput> Items,
    string? TipeJaminanId = null,
    string? KelasId = null,
    DateTime? TransactionDate = null,
    string LayananResepId = "",
    decimal DiskonLain = 0,
    decimal BiayaLain = 0,
    decimal Pembulatan = 0,
    bool? IsRanap = null,
    string? PenjualanId = null,
    string AntrianId = "",
    int NoUrut = 0
) : IRequest<string>;

/// <summary>
/// Input baris item untuk penjualan bebas walk-in OTC (Jenis 3).
/// </summary>
public record PenjualanWalkInItemInput(
    string BrgId,
    string BrgName,
    string SatuanId,
    string SatuanName,
    decimal Qty,
    decimal? CustomHargaSatuan = null,
    decimal? CustomDiskon = null,
    decimal? CustomBiaya = null,
    decimal? CustomTaxProsen = null,
    decimal? CustomFee = null,
    string Etiket = "",
    decimal EtiketQty = 0,
    decimal EtiketHari = 0,
    string EtiketKdPakai = "",
    string EtiketCatatan = "",
    bool IsRacik = false,
    bool IsKomponen = false,
    string RacikId = "",
    IReadOnlyList<PenjualanDirectRacikComponentInput>? RacikComponents = null);

/// <summary>
/// Command penerbitan tagihan farmasi Jenis 3 (Walk-in OTC) tanpa registrasi dan resep.
/// </summary>
public record PenjualanCreateWalkInCmd(
    string UserId,
    string PembeliName,
    string LayananId,
    IReadOnlyList<PenjualanWalkInItemInput> Items,
    string PembeliAlamat = "",
    string PembeliKota = "",
    string Sex = "",
    DateTime? TransactionDate = null,
    decimal DiskonLain = 0,
    decimal BiayaLain = 0,
    decimal Pembulatan = 0,
    string? PenjualanId = null,
    string AntrianId = "",
    int NoUrut = 0
) : IRequest<string>;

/// <summary>
/// Command pembaruan in-place transaksi penjualan farmasi (Jenis 1, 2, dan 3) yang masih mutabel.
/// </summary>
public record PenjualanUpdateCmd(
    string UserId,
    string PenjualanId,
    IReadOnlyList<PenjualanDirectItemInput> Items,
    string? DokterId = null,
    string? PasienName = null,
    string? PasienAlamat = null,
    string? PasienKota = null,
    string? Sex = null,
    decimal DiskonLain = 0,
    decimal BiayaLain = 0,
    decimal Pembulatan = 0
) : IRequest<PenjualanDetailResponse>;

/// <summary>
/// Command pembatalan tagihan farmasi (Soft-Void) dengan validasi mutabilitas ADR-APT-003.
/// </summary>
public record PenjualanVoidCmd(
    string UserId,
    string PenjualanId,
    string Reason,
    DateTime? VoidAt = null
) : IRequest<Unit>;

/// <summary>
/// Command internal hook pembaruan data serah terima fisik obat dari modul Dispensing.
/// </summary>
public record PenjualanUpdateHandoverInfoCmd(
    string UserId,
    string PenjualanId,
    DateTime TglSerah,
    string JamSerah,
    string PetugasSerah,
    string TrsMutasiId
) : IRequest<Unit>;

#endregion

#region Command Handlers

/// <summary>
/// Handler pembentukan tagihan Jenis 1 berbasis telaah resep dengan automated BPJS mixed-payer split.
/// </summary>
public class PenjualanCreateFromTelaahHandler : IRequestHandler<PenjualanCreateFromTelaahCmd, IReadOnlyList<string>>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly ITelaahResepRepo _telaahRepo;
    private readonly IResepRepo _resepRepo;
    private readonly IRegRepo _regRepo;
    private readonly ITrkTarifPricingPort _pricingPort;
    private readonly ITrkBillingChargePort _billingChargePort;
    private readonly IAptAuthorizationPolicy _auth;
    private readonly IFornasCheckPort _fornasCheckPort;
    private readonly IPasienRepo? _pasienRepo;
    private readonly IPharmacyQueueMappingRepo? _mappingRepo;
    private readonly IApotekQueueEntryRepo? _queueEntryRepo;
    private readonly IPharmacyQueuePublisher? _publisher;
    private readonly ITrackerPharmacyPort? _trackerPort;
    private readonly IPharmacyServicePointRepo? _servicePointRepo;

    public PenjualanCreateFromTelaahHandler(
        IPenjualanRepo penjualanRepo,
        ITelaahResepRepo telaahRepo,
        IResepRepo resepRepo,
        IRegRepo regRepo,
        ITrkTarifPricingPort pricingPort,
        ITrkBillingChargePort billingChargePort,
        IAptAuthorizationPolicy auth,
        IFornasCheckPort? fornasCheckPort = null,
        IPasienRepo? pasienRepo = null,
        IPharmacyQueueMappingRepo? mappingRepo = null,
        IApotekQueueEntryRepo? queueEntryRepo = null,
        IPharmacyQueuePublisher? publisher = null,
        ITrackerPharmacyPort? trackerPort = null,
        IPharmacyServicePointRepo? servicePointRepo = null)
    {
        _penjualanRepo = penjualanRepo;
        _telaahRepo = telaahRepo;
        _resepRepo = resepRepo;
        _regRepo = regRepo;
        _pricingPort = pricingPort;
        _billingChargePort = billingChargePort;
        _auth = auth;
        _fornasCheckPort = fornasCheckPort ?? new DefaultFornasCheckPort();
        _pasienRepo = pasienRepo;
        _mappingRepo = mappingRepo;
        _queueEntryRepo = queueEntryRepo;
        _publisher = publisher;
        _trackerPort = trackerPort;
        _servicePointRepo = servicePointRepo;
    }

    public async Task<IReadOnlyList<string>> Handle(PenjualanCreateFromTelaahCmd request, CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PenjualanCreateFromTelaahCmd), request.UserId);
        Guard.Against.NullOrWhiteSpace(request.ResepId, nameof(request.ResepId));

        // Idempotency: Jika tagihan aktif sudah terbit untuk resep ini, kembalikan daftar ID penjualan eksis
        var existingSales = _penjualanRepo.ListByResep(request.ResepId)
            .Where(x => !x.IsVoid)
            .ToList();
        if (existingSales.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(request.AntrianId) && request.NoUrut > 0 && _queueEntryRepo != null)
            {
                var entryOpt = _queueEntryRepo.Get(request.AntrianId, request.NoUrut);
                if (entryOpt.HasValue)
                {
                    var entry = entryOpt.Value;
                    var now = DateTime.Now;

                    if (_mappingRepo != null)
                    {
                        var existingMapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.ResepKerja, request.ResepId);
                        if (!existingMapping.HasValue)
                            existingMapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.Resep, request.ResepId);

                        if (existingMapping.HasValue)
                        {
                            var m = existingMapping.Value;
                            m.MarkPasienHadir(now);
                            _mappingRepo.Save(m);
                        }
                        else
                        {
                            var m = QueueMappingModel.Create(
                                demandKind: QueueDemandKindEnum.ResepKerja,
                                demandId: request.ResepId,
                                antrianId: request.AntrianId,
                                noUrut: request.NoUrut,
                                pasienTrackerId: "",
                                mappingMethod: QueueMappingMethodEnum.Manual,
                                mappedBy: request.UserId,
                                mappedAt: now,
                                pasienHadir: true,
                                pasienHadirAt: now);
                            m.MarkPasienHadir(now);
                            _mappingRepo.Save(m);
                        }
                    }

                    if (string.IsNullOrWhiteSpace(entry.RegId))
                    {
                        var resepOpt = _resepRepo.LoadEntity(ResepModel.Key(request.ResepId));
                        if (resepOpt.HasValue)
                        {
                            var r = resepOpt.Value;
                            var bRegId = r.Register?.RegId ?? "";
                            var bPasienId = r.Register?.PasienId ?? "";
                            if (!string.IsNullOrWhiteSpace(bRegId) || !string.IsNullOrWhiteSpace(bPasienId))
                                entry.AssignRegistration(bRegId, bPasienId);
                        }
                    }

                    if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.DILEWATI)
                    {
                        entry.StartServicePenerimaan(now);
                        _trackerPort?.ServeOnce(entry.AntrianId, entry.NoUrut, "-", request.ResepId, now);
                    }

                    if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.PENERIMAAN or ApotekPhaseEnum.DILEWATI)
                    {
                        entry.TransitionToPenyiapan();
                    }

                    _queueEntryRepo.SaveChanges(entry);

                    if (_publisher != null)
                    {
                        var spOpt = _servicePointRepo?.Get(entry.ServicePointId);
                        var depoId = spOpt?.HasValue == true ? spOpt.Value.Value.LayananId : "";
                        await _publisher.PublishWorklistRefresh(depoId, cancellationToken);
                    }
                }
            }
            return existingSales.Select(x => x.PenjualanId).ToList();
        }

        // 1. Memuat telaah resep
        var telaah = _telaahRepo.LoadByResep(request.ResepId)
            .GetValueOrThrow($"Dokumen Telaah Resep untuk '{request.ResepId}' tidak ditemukan.");

        // 2. Memvalidasi kelolosan telaah klinis
        if (telaah.TelaahStatus != TelaahStatusEnum.Approved && telaah.TelaahStatus != TelaahStatusEnum.PartiallyApproved)
        {
            throw new ApotekDomainException(
                $"Resep '{request.ResepId}' tidak dapat diproses penjualan karena telaah belum Approved atau PartiallyApproved (Status saat ini: {telaah.TelaahStatus}).");
        }

        // 3. Membaca AcceptedItems (hanya wajib bila client tidak mengirim override Items)
        var hasCustomItems = request.Items is { Count: > 0 };
        var acceptedItems = telaah.AcceptedItems();
        if (!hasCustomItems && acceptedItems.Count == 0)
        {
            throw new ApotekDomainException($"Resep '{request.ResepId}' tidak memiliki item obat yang disetujui (Accepted).");
        }

        // 4. Memuat Resep dan Registrasi
        var resep = _resepRepo.LoadEntity(ResepModel.Key(request.ResepId))
            .GetValueOrThrow($"Resep '{request.ResepId}' tidak ditemukan.");

        var regId = !string.IsNullOrWhiteSpace(resep.Register.RegId) ? resep.Register.RegId : telaah.RegId;
        var regOpt = _regRepo.LoadEntity(RegModel.Key(regId));
        var reg = regOpt.HasValue ? regOpt.Value : null;

        var pasienName = !string.IsNullOrWhiteSpace(resep.Register.PasienName)
            ? resep.Register.PasienName
            : (reg?.Pasien?.PasienName ?? "Pasien");

        var pasienAlamat = "";
        var pasienAlamat2 = "";
        var pasienKota = "";
        var sex = "";

        if (_pasienRepo != null && !string.IsNullOrWhiteSpace(resep.Register.PasienId))
        {
            var pOpt = _pasienRepo.LoadEntity(PasienModel.Key(resep.Register.PasienId));
            if (pOpt.HasValue)
            {
                var p = pOpt.Value;
                var alamatArr = p.Person?.Alamat?.Alamat;
                pasienAlamat = (alamatArr != null && alamatArr.Length > 0) ? alamatArr[0] : "";
                pasienAlamat2 = (alamatArr != null && alamatArr.Length > 1) ? alamatArr[1] : "";
                pasienKota = p.Person?.Alamat?.Kota ?? "";
                sex = p.Person?.Gender ?? "";
            }
        }

        var dokterId = !string.IsNullOrWhiteSpace(resep.Dokter.DokterId) && resep.Dokter.DokterId != "-"
            ? resep.Dokter.DokterId
            : (reg?.Dokter?.PpaId ?? "DOK01");

        var layananId = !string.IsNullOrWhiteSpace(request.LayananId)
            ? request.LayananId
            : (!string.IsNullOrWhiteSpace(resep.LayananStok.LayananId) && resep.LayananStok.LayananId != "-"
                ? resep.LayananStok.LayananId
                : (!string.IsNullOrWhiteSpace(resep.Layanan.LayananId) && resep.Layanan.LayananId != "-"
                    ? resep.Layanan.LayananId
                    : "APT01"));

        var tipeJaminanId = !string.IsNullOrWhiteSpace(request.TipeJaminanId)
            ? request.TipeJaminanId
            : (!string.IsNullOrWhiteSpace(reg?.TipeJaminan?.TipeJaminanId)
                ? reg.TipeJaminan.TipeJaminanId
                : "00000");

        var kelasId = !string.IsNullOrWhiteSpace(request.KelasId)
            ? request.KelasId
            : (!string.IsNullOrWhiteSpace(reg?.Kelas?.KelasId)
                ? reg.Kelas.KelasId
                : "3");

        var isRanap = request.IsRanap ?? (reg != null && reg.JenisReg is JenisRegEnum.RegInap or JenisRegEnum.ExternalInap);
        var trsDate = request.TransactionDate ?? DateTime.Now;

        // 5. Evaluasi Pemisahan Multi-Payer (Mixed-Payer Split)
        bool isBpjs = string.Equals(tipeJaminanId, "JKN00", StringComparison.OrdinalIgnoreCase);
        var createdIds = new List<string>();

        string depoIdToRefresh = string.Empty;
        using var trans = TransHelper.NewScope();

        if (hasCustomItems)
        {
            var customItems = request.Items!;
            var fornasDirectItems = new List<PenjualanDirectItemInput>();
            var nonFornasDirectItems = new List<PenjualanDirectItemInput>();

            if (isBpjs)
            {
                foreach (var item in customItems)
                {
                    if (IsDirectItemNonFornas(item, regId, request.NonFornasBrgIds))
                        nonFornasDirectItems.Add(item);
                    else
                        fornasDirectItems.Add(item);
                }
            }

            if (isBpjs && fornasDirectItems.Count > 0 && nonFornasDirectItems.Count > 0)
            {
                var bpjsModel = CreateDUFromDirectItems(
                    request.ResepId, regId, pasienName, pasienAlamat, pasienAlamat2, pasienKota, sex,
                    dokterId, layananId, resep.Layanan.LayananId, "JKN00", kelasId, request.UserId, trsDate,
                    fornasDirectItems, isBpjsDoc: true, isRanap: isRanap,
                    request.DiskonLain, request.BiayaLain, request.Pembulatan, editLevel: 'A');

                var mandiriModel = CreateDUFromDirectItems(
                    request.ResepId, regId, pasienName, pasienAlamat, pasienAlamat2, pasienKota, sex,
                    dokterId, layananId, resep.Layanan.LayananId, "00000", kelasId, request.UserId, trsDate,
                    nonFornasDirectItems, isBpjsDoc: false, isRanap: isRanap,
                    0m, 0m, 0m, editLevel: 'B');

                SaveAndCharge(bpjsModel, regId, layananId, kelasId, request.UserId, trsDate, isRanap, request.ResepId);
                SaveAndCharge(mandiriModel, regId, layananId, kelasId, request.UserId, trsDate, isRanap, request.ResepId);

                createdIds.Add(bpjsModel.PenjualanId);
                createdIds.Add(mandiriModel.PenjualanId);
            }
            else
            {
                var targetTipeJaminan = isBpjs ? (fornasDirectItems.Count > 0 ? "JKN00" : "00000") : tipeJaminanId;
                var isBpjsDoc = string.Equals(targetTipeJaminan, "JKN00", StringComparison.OrdinalIgnoreCase);
                var model = CreateDUFromDirectItems(
                    request.ResepId, regId, pasienName, pasienAlamat, pasienAlamat2, pasienKota, sex,
                    dokterId, layananId, resep.Layanan.LayananId, targetTipeJaminan, kelasId, request.UserId, trsDate,
                    customItems, isBpjsDoc: isBpjsDoc, isRanap: isRanap,
                    request.DiskonLain, request.BiayaLain, request.Pembulatan, editLevel: 'A');

                SaveAndCharge(model, regId, layananId, kelasId, request.UserId, trsDate, isRanap, request.ResepId);
                createdIds.Add(model.PenjualanId);
            }
        }
        else
        {
            var fornasItems = new List<TelaahResepItemModel>();
            var nonFornasItems = new List<TelaahResepItemModel>();

            if (isBpjs)
            {
                foreach (var item in acceptedItems)
                {
                    bool isNonFornas = false;
                    if (request.NonFornasBrgIds != null && request.NonFornasBrgIds.Contains(item.AcceptedBrgId))
                    {
                        isNonFornas = true;
                    }
                    else if (!_fornasCheckPort.IsFornas(regId, item.AcceptedBrgId))
                    {
                        isNonFornas = true;
                    }

                    if (isNonFornas)
                        nonFornasItems.Add(item);
                    else
                        fornasItems.Add(item);
                }
            }

            if (isBpjs && fornasItems.Count > 0 && nonFornasItems.Count > 0)
            {
                // Pemisahan otomatis menjadi 2 DU dokumen terpisah
                // 1. Dokumen DU BPJS (Fornas)
                var bpjsModel = CreateDUFromItems(
                    request.ResepId, regId, pasienName, pasienAlamat, pasienAlamat2, pasienKota, sex,
                    dokterId, layananId, resep.Layanan.LayananId, "JKN00", kelasId, request.UserId, trsDate,
                    fornasItems, isBpjsDoc: true, isRanap: isRanap, resep, editLevel: 'A');

                // 2. Dokumen DU Pasien Umum Mandiri (Non-Fornas)
                var mandiriModel = CreateDUFromItems(
                    request.ResepId, regId, pasienName, pasienAlamat, pasienAlamat2, pasienKota, sex,
                    dokterId, layananId, resep.Layanan.LayananId, "00000", kelasId, request.UserId, trsDate,
                    nonFornasItems, isBpjsDoc: false, isRanap: isRanap, resep, editLevel: 'B');

                SaveAndCharge(bpjsModel, regId, layananId, kelasId, request.UserId, trsDate, isRanap, request.ResepId);
                SaveAndCharge(mandiriModel, regId, layananId, kelasId, request.UserId, trsDate, isRanap, request.ResepId);

                createdIds.Add(bpjsModel.PenjualanId);
                createdIds.Add(mandiriModel.PenjualanId);
            }
            else
            {
                var targetTipeJaminan = isBpjs ? (fornasItems.Count > 0 ? "JKN00" : "00000") : tipeJaminanId;
                var isBpjsDoc = string.Equals(targetTipeJaminan, "JKN00", StringComparison.OrdinalIgnoreCase);
                var model = CreateDUFromItems(
                    request.ResepId, regId, pasienName, pasienAlamat, pasienAlamat2, pasienKota, sex,
                    dokterId, layananId, resep.Layanan.LayananId, targetTipeJaminan, kelasId, request.UserId, trsDate,
                    acceptedItems, isBpjsDoc: isBpjsDoc, isRanap: isRanap, resep, editLevel: 'A');

                SaveAndCharge(model, regId, layananId, kelasId, request.UserId, trsDate, isRanap, request.ResepId);
                createdIds.Add(model.PenjualanId);
            }
        }

        if (!string.IsNullOrWhiteSpace(request.AntrianId) && request.NoUrut > 0 && _queueEntryRepo != null)
        {
            var entryOpt = _queueEntryRepo.Get(request.AntrianId, request.NoUrut);
            if (entryOpt.HasValue)
            {
                var entry = entryOpt.Value;
                var now = trsDate;

                if (_mappingRepo != null)
                {
                    var existingMapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.ResepKerja, request.ResepId);
                    if (!existingMapping.HasValue)
                        existingMapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.Resep, request.ResepId);

                    if (existingMapping.HasValue)
                    {
                        var m = existingMapping.Value;
                        m.MarkPasienHadir(now);
                        _mappingRepo.Save(m);
                    }
                    else
                    {
                        var m = QueueMappingModel.Create(
                            demandKind: QueueDemandKindEnum.ResepKerja,
                            demandId: request.ResepId,
                            antrianId: request.AntrianId,
                            noUrut: request.NoUrut,
                            pasienTrackerId: "",
                            mappingMethod: QueueMappingMethodEnum.Manual,
                            mappedBy: request.UserId,
                            mappedAt: now,
                            pasienHadir: true,
                            pasienHadirAt: now);
                        m.MarkPasienHadir(now);
                        _mappingRepo.Save(m);
                    }
                }

                if (string.IsNullOrWhiteSpace(entry.RegId))
                {
                    var bRegId = !string.IsNullOrWhiteSpace(resep.Register?.RegId) ? resep.Register.RegId : (reg?.RegId ?? "");
                    var bPasienId = !string.IsNullOrWhiteSpace(resep.Register?.PasienId) ? resep.Register.PasienId : (reg?.Pasien?.PasienId ?? "");
                    if (!string.IsNullOrWhiteSpace(bRegId) || !string.IsNullOrWhiteSpace(bPasienId))
                    {
                        entry.AssignRegistration(bRegId, bPasienId);
                    }
                }

                if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.DILEWATI)
                {
                    entry.StartServicePenerimaan(now);
                    _trackerPort?.ServeOnce(entry.AntrianId, entry.NoUrut, "-", request.ResepId, now);
                }

                if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.PENERIMAAN or ApotekPhaseEnum.DILEWATI)
                {
                    entry.TransitionToPenyiapan();
                }

                _queueEntryRepo.SaveChanges(entry);

                var spOpt = _servicePointRepo?.Get(entry.ServicePointId);
                if (spOpt?.HasValue == true)
                    depoIdToRefresh = spOpt.Value.Value.LayananId;
            }
        }

        trans.Complete();

        if (_publisher != null && !string.IsNullOrWhiteSpace(request.AntrianId))
        {
            await _publisher.PublishWorklistRefresh(depoIdToRefresh, cancellationToken);
        }

        return createdIds;
    }

    private bool IsDirectItemNonFornas(
        PenjualanDirectItemInput item,
        string regId,
        IReadOnlyList<string>? nonFornasBrgIds)
    {
        if (item.IsRacik && item.RacikComponents is { Count: > 0 })
        {
            return item.RacikComponents.Any(c =>
                (nonFornasBrgIds != null && nonFornasBrgIds.Contains(c.BrgId))
                || !_fornasCheckPort.IsFornas(regId, c.BrgId));
        }

        return (nonFornasBrgIds != null && nonFornasBrgIds.Contains(item.BrgId))
            || !_fornasCheckPort.IsFornas(regId, item.BrgId);
    }

    private PenjualanModel CreateDUFromDirectItems(
        string resepId,
        string regId,
        string pasienName,
        string pasienAlamat,
        string pasienAlamat2,
        string pasienKota,
        string sex,
        string dokterId,
        string layananId,
        string layananResepId,
        string tipeJaminanId,
        string kelasId,
        string petugasId,
        DateTime trsDate,
        IReadOnlyList<PenjualanDirectItemInput> items,
        bool isBpjsDoc,
        bool isRanap,
        decimal diskonLain,
        decimal biayaLain,
        decimal pembulatan,
        char editLevel = 'A')
    {
        var penjualanId = PenjualanModel.GenerateUniqueId(editLevel);
        var domainItems = new List<PenjualanItemModel>();
        int noUrut = 1;

        foreach (var item in items)
        {
            if (item.IsRacik)
            {
                if (item.RacikComponents == null || item.RacikComponents.Count == 0)
                    throw new ApotekDomainException("Item racikan wajib memiliki minimal satu komponen bahan.");

                var parentBrgId = string.IsNullOrWhiteSpace(item.BrgId) ? "RACIK" : item.BrgId;
                var parentItemId = $"{penjualanId}{noUrut:D3}";
                var racikFee = _pricingPort.GetBiayaPerResepR(tipeJaminanId, isRanap);
                var racikNilaiKlaim = isBpjsDoc ? racikFee : 0m;

                domainItems.Add(PenjualanItemModel.Create(
                    noUrut: noUrut++,
                    penjualanItemId: parentItemId,
                    brgId: parentBrgId,
                    brgName: item.BrgName,
                    satuanId: item.SatuanId,
                    satuanName: item.SatuanName,
                    qty: item.Qty,
                    hargaSatuan: 0m,
                    diskon: 0m,
                    biaya: 0m,
                    taxProsen: 0m,
                    taxRupiah: 0m,
                    fee: racikFee,
                    etiket: item.Etiket,
                    etiketQty: item.EtiketQty,
                    etiketHari: item.EtiketHari,
                    etiketKdPakai: item.EtiketKdPakai,
                    etiketCatatan: item.EtiketCatatan,
                    isRacik: true,
                    isKomponen: false,
                    racikId: "",
                    isBeliBebas: false,
                    nilaiKlaim: racikNilaiKlaim));

                foreach (var comp in item.RacikComponents)
                {
                    var compItemId = $"{penjualanId}{noUrut:D3}";
                    domainItems.Add(BuildServerPricedItem(
                        noUrut: noUrut++,
                        penjualanItemId: compItemId,
                        brgId: comp.BrgId,
                        brgName: comp.BrgName,
                        satuanId: comp.SatuanId,
                        satuanName: comp.SatuanName,
                        qty: comp.Qty,
                        tipeJaminanId: tipeJaminanId,
                        trsDate: trsDate,
                        isRanap: isRanap,
                        isBpjsDoc: isBpjsDoc,
                        fee: 0m,
                        etiket: "",
                        etiketQty: 0m,
                        etiketHari: 0m,
                        etiketKdPakai: "",
                        etiketCatatan: comp.EtiketCatatan,
                        isRacik: false,
                        isKomponen: true,
                        racikId: parentItemId));
                }

                continue;
            }

            var itemId = $"{penjualanId}{noUrut:D3}";
            domainItems.Add(BuildServerPricedItem(
                noUrut: noUrut++,
                penjualanItemId: itemId,
                brgId: item.BrgId,
                brgName: item.BrgName,
                satuanId: item.SatuanId,
                satuanName: item.SatuanName,
                qty: item.Qty,
                tipeJaminanId: tipeJaminanId,
                trsDate: trsDate,
                isRanap: isRanap,
                isBpjsDoc: isBpjsDoc,
                fee: 0m,
                etiket: item.Etiket,
                etiketQty: item.EtiketQty,
                etiketHari: item.EtiketHari,
                etiketKdPakai: item.EtiketKdPakai,
                etiketCatatan: item.EtiketCatatan,
                isRacik: false,
                isKomponen: item.IsKomponen,
                racikId: item.RacikId));
        }

        if (pembulatan == 0)
        {
            var rounding = _pricingPort.CalculateRounding(domainItems.Sum(x => x.Total) - diskonLain + biayaLain);
            pembulatan = rounding.RoundingDifference;
        }

        return PenjualanModel.CreateFromTelaah(
            resepId: resepId,
            regId: regId,
            pasienName: pasienName,
            dokterId: dokterId,
            layananId: layananId,
            layananResepId: layananResepId,
            tipeJaminanId: tipeJaminanId,
            kelasId: kelasId,
            petugasId: petugasId,
            penjualanDate: trsDate,
            items: domainItems,
            pasienAlamat: pasienAlamat,
            pasienAlamat2: pasienAlamat2,
            pasienKota: pasienKota,
            sex: sex,
            diskonLain: diskonLain,
            biayaLain: biayaLain,
            pembulatan: pembulatan,
            penjualanId: penjualanId);
    }

    private PenjualanItemModel BuildServerPricedItem(
        int noUrut,
        string penjualanItemId,
        string brgId,
        string brgName,
        string satuanId,
        string satuanName,
        decimal qty,
        string tipeJaminanId,
        DateTime trsDate,
        bool isRanap,
        bool isBpjsDoc,
        decimal fee,
        string etiket,
        decimal etiketQty,
        decimal etiketHari,
        string etiketKdPakai,
        string etiketCatatan,
        bool isRacik,
        bool isKomponen,
        string racikId)
    {
        TrkTarifItemPricingResult pricing;
        try
        {
            pricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                BrgId: brgId,
                TipeJaminanId: tipeJaminanId,
                TransactionDate: trsDate,
                Qty: qty,
                SatuanId: satuanId,
                IsRanap: isRanap));
        }
        catch (Exception ex) when (ex is HnaNotFoundException or KeyNotFoundException)
        {
            throw new ApotekDomainException(
                $"Harga jual tidak tersedia untuk barang '{brgId}' - {brgName}. " +
                $"Tetapkan Harga Jual Fix atau terbitkan batch HNA terlebih dahulu.");
        }

        var hargaSatuan = pricing.HargaSatuan;
        var diskon = Math.Round(qty * hargaSatuan * pricing.DiskonPersen / 100m, 2);
        var biaya = pricing.BiayaPerObat_r;
        var taxProsen = hargaSatuan == 0m ? 0m : _pricingPort.GetTaxPersen(tipeJaminanId, isRanap);
        var subTotal = (qty * hargaSatuan) - diskon;
        var taxRupiah = taxProsen > 0m ? Math.Round(subTotal * taxProsen / 100m, 2) : 0m;
        var nilaiKlaim = isBpjsDoc ? (subTotal + biaya + taxRupiah + fee) : 0m;

        return PenjualanItemModel.Create(
            noUrut: noUrut,
            penjualanItemId: penjualanItemId,
            brgId: brgId,
            brgName: brgName,
            satuanId: satuanId,
            satuanName: satuanName,
            qty: qty,
            hargaSatuan: hargaSatuan,
            diskon: diskon,
            biaya: biaya,
            taxProsen: taxProsen,
            taxRupiah: taxRupiah,
            fee: fee,
            etiket: etiket,
            etiketQty: etiketQty,
            etiketHari: etiketHari,
            etiketKdPakai: etiketKdPakai,
            etiketCatatan: etiketCatatan,
            isRacik: isRacik,
            isKomponen: isKomponen,
            racikId: racikId,
            isBeliBebas: false,
            nilaiKlaim: nilaiKlaim);
    }

    private PenjualanModel CreateDUFromItems(
        string resepId,
        string regId,
        string pasienName,
        string pasienAlamat,
        string pasienAlamat2,
        string pasienKota,
        string sex,
        string dokterId,
        string layananId,
        string layananResepId,
        string tipeJaminanId,
        string kelasId,
        string petugasId,
        DateTime trsDate,
        IReadOnlyList<TelaahResepItemModel> items,
        bool isBpjsDoc,
        bool isRanap,
        ResepModel resep,
        char editLevel = 'A')
    {
        var penjualanId = PenjualanModel.GenerateUniqueId(editLevel);
        var domainItems = new List<PenjualanItemModel>();
        int noUrut = 1;
        var activeTaxPersen = _pricingPort.GetTaxPersen(tipeJaminanId, isRanap);

        foreach (var telaahItem in items)
        {
            var origObat = resep.ListObat.FirstOrDefault(x => x.NoUrut == telaahItem.ResepItemNo)
                ?? resep.ListObat.FirstOrDefault(x => x.Brg.BrgId == telaahItem.PrescribedBrgId);

            var satuanId = origObat?.Satuan?.SatuanId ?? "TAB";
            var satuanName = origObat?.Satuan?.SatuanName ?? "Tablet";
            var isRacik = origObat?.IsRacik ?? false;
            var listItemRacik = origObat?.ListItemRacik?.ToList();
            if (isRacik && (listItemRacik == null || listItemRacik.Count == 0))
                throw new ApotekDomainException("Item racikan wajib memiliki minimal satu komponen bahan.");
            var etiket = origObat?.Etiket?.Signa ?? "";
            var etiketCatatan = origObat?.Etiket?.Note ?? "";

            var pricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                BrgId: telaahItem.AcceptedBrgId,
                TipeJaminanId: tipeJaminanId,
                TransactionDate: trsDate,
                Qty: telaahItem.AcceptedQty,
                SatuanId: satuanId,
                IsRanap: isRanap));

            var hargaSatuan = pricing.HargaSatuan;
            var diskon = Math.Round(telaahItem.AcceptedQty * pricing.HargaSatuan * pricing.DiskonPersen / 100m, 2);
            var biaya = pricing.BiayaPerObat_r;
            var fee = isRacik ? pricing.BiayaPerResep_R : 0m;
            var taxProsen = hargaSatuan == 0m ? 0m : activeTaxPersen;
            var subTotal = (telaahItem.AcceptedQty * hargaSatuan) - diskon;
            var taxRupiah = taxProsen > 0m ? Math.Round(subTotal * taxProsen / 100m, 2) : 0m;
            var total = subTotal + biaya + taxRupiah + fee;
            var nilaiKlaim = isBpjsDoc ? total : 0m;

            var itemId = $"{penjualanId}{noUrut:D3}";
            var lineItem = PenjualanItemModel.Create(
                noUrut: noUrut++,
                penjualanItemId: itemId,
                brgId: telaahItem.AcceptedBrgId,
                brgName: telaahItem.AcceptedBrgName,
                satuanId: satuanId,
                satuanName: satuanName,
                qty: telaahItem.AcceptedQty,
                hargaSatuan: hargaSatuan,
                diskon: diskon,
                biaya: biaya,
                taxProsen: taxProsen,
                taxRupiah: taxRupiah,
                fee: fee,
                etiket: etiket,
                etiketQty: origObat?.Etiket?.UnitDose ?? 0,
                etiketHari: origObat?.Etiket?.Frequency ?? 0,
                etiketKdPakai: origObat?.Etiket?.MealRelation ?? "",
                etiketCatatan: etiketCatatan,
                isRacik: isRacik,
                isKomponen: false,
                racikId: "",
                isBeliBebas: false,
                nilaiKlaim: nilaiKlaim);

            domainItems.Add(lineItem);

            // Komponen racikan jika ada
            if (isRacik && listItemRacik != null)
            {
                foreach (var komp in listItemRacik)
                {
                    var kompPricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                        BrgId: komp.Brg.BrgId,
                        TipeJaminanId: tipeJaminanId,
                        TransactionDate: trsDate,
                        Qty: komp.Qty,
                        SatuanId: komp.Satuan?.SatuanId ?? "TAB",
                        IsRanap: isRanap));

                    var kompTaxProsen = kompPricing.HargaSatuan == 0m ? 0m : activeTaxPersen;
                    var kompSubTotal = komp.Qty * kompPricing.HargaSatuan;
                    var kompTaxRupiah = kompTaxProsen > 0m ? Math.Round(kompSubTotal * kompTaxProsen / 100m, 2) : 0m;
                    var kompTotal = kompSubTotal + kompTaxRupiah;
                    var kompItemId = $"{penjualanId}{noUrut:D3}";

                    var kompLineItem = PenjualanItemModel.Create(
                        noUrut: noUrut++,
                        penjualanItemId: kompItemId,
                        brgId: komp.Brg.BrgId,
                        brgName: komp.Brg.BrgName,
                        satuanId: komp.Satuan?.SatuanId ?? "TAB",
                        satuanName: komp.Satuan?.SatuanName ?? "Tablet",
                        qty: komp.Qty,
                        hargaSatuan: kompPricing.HargaSatuan,
                        diskon: 0m,
                        biaya: 0m,
                        taxProsen: kompTaxProsen,
                        taxRupiah: kompTaxRupiah,
                        fee: 0m,
                        etiket: "",
                        etiketQty: 0,
                        etiketHari: 0,
                        etiketKdPakai: "",
                        etiketCatatan: "",
                        isRacik: false,
                        isKomponen: true,
                        racikId: itemId,
                        isBeliBebas: false,
                        nilaiKlaim: isBpjsDoc ? kompTotal : 0m);

                    domainItems.Add(kompLineItem);
                }
            }
        }

        var rounding = _pricingPort.CalculateRounding(domainItems.Sum(x => x.Total));

        var model = PenjualanModel.CreateFromTelaah(
            resepId: resepId,
            regId: regId,
            pasienName: pasienName,
            dokterId: dokterId,
            layananId: layananId,
            tipeJaminanId: tipeJaminanId,
            kelasId: kelasId,
            petugasId: petugasId,
            penjualanDate: trsDate,
            items: domainItems,
            layananResepId: layananResepId,
            pasienAlamat: pasienAlamat,
            pasienAlamat2: pasienAlamat2,
            pasienKota: pasienKota,
            sex: sex,
            pembulatan: rounding.RoundingDifference,
            penjualanId: penjualanId);

        return model;
    }

    private void SaveAndCharge(
        PenjualanModel model,
        string regId,
        string layananId,
        string kelasId,
        string userId,
        DateTime trsDate,
        bool isRanap,
        string resepId)
    {
        if (isRanap)
        {
            var chargeReq = new TrkBillingChargeRequest(
                PenjualanId: model.PenjualanId,
                RegId: regId,
                LayananId: layananId,
                KelasId: kelasId,
                PetugasId: userId,
                TransactionDate: trsDate,
                SubTotal: model.SubTotal,
                Diskon: model.DiskonLain,
                Biaya: model.BiayaLain,
                Tax: model.SumTaxRupiah,
                Total: model.GrandTotal,
                Keterangan: $"Penjualan Farmasi DU ({model.PenjualanId}) Resep {resepId}");

            var chargeId = _billingChargePort.PostBillingCharge(chargeReq);
            model.SetChargeId(chargeId);
        }

        _penjualanRepo.SaveChanges(model);
    }
}

/// <summary>
/// Handler pembentukan tagihan Jenis 2 (Penjualan Langsung Registrasi).
/// </summary>
public class PenjualanCreateDirectHandler : IRequestHandler<PenjualanCreateDirectCmd, string>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly IRegRepo _regRepo;
    private readonly ITrkTarifPricingPort _pricingPort;
    private readonly ITrkBillingChargePort _billingChargePort;
    private readonly IAptAuthorizationPolicy _auth;
    private readonly IPasienRepo? _pasienRepo;
    private readonly IPharmacyQueueMappingRepo? _mappingRepo;
    private readonly IApotekQueueEntryRepo? _queueEntryRepo;
    private readonly IPharmacyQueuePublisher? _publisher;
    private readonly ITrackerPharmacyPort? _trackerPort;
    private readonly IPharmacyServicePointRepo? _servicePointRepo;
    private readonly ITglJamProvider? _tglJamProvider;

    public PenjualanCreateDirectHandler(
        IPenjualanRepo penjualanRepo,
        IRegRepo regRepo,
        ITrkTarifPricingPort pricingPort,
        ITrkBillingChargePort billingChargePort,
        IAptAuthorizationPolicy auth,
        IPasienRepo? pasienRepo = null,
        IPharmacyQueueMappingRepo? mappingRepo = null,
        IApotekQueueEntryRepo? queueEntryRepo = null,
        IPharmacyQueuePublisher? publisher = null,
        ITrackerPharmacyPort? trackerPort = null,
        IPharmacyServicePointRepo? servicePointRepo = null,
        ITglJamProvider? tglJamProvider = null)
    {
        _penjualanRepo = penjualanRepo;
        _regRepo = regRepo;
        _pricingPort = pricingPort;
        _billingChargePort = billingChargePort;
        _auth = auth;
        _pasienRepo = pasienRepo;
        _mappingRepo = mappingRepo;
        _queueEntryRepo = queueEntryRepo;
        _publisher = publisher;
        _trackerPort = trackerPort;
        _servicePointRepo = servicePointRepo;
        _tglJamProvider = tglJamProvider;
    }

    public async Task<string> Handle(PenjualanCreateDirectCmd request, CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PenjualanCreateDirectCmd), request.UserId);
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));
        Guard.Against.NullOrWhiteSpace(request.DokterId, nameof(request.DokterId));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));

        if (request.Items == null || request.Items.Count == 0)
            throw new ApotekDomainException("Penjualan langsung registrasi wajib memiliki minimal satu baris item.");

        // Validasi keabsahan registrasi pasien aktif
        var regOpt = _regRepo.LoadEntity(RegModel.Key(request.RegId));
        if (!regOpt.HasValue)
            throw new KeyNotFoundException($"Registrasi '{request.RegId}' tidak ditemukan.");

        var reg = regOpt.Value;
        if (!reg.IsAktif)
            throw new ApotekDomainException($"Registrasi '{request.RegId}' tidak aktif atau sudah keluar/batal.");

        var tipeJaminanId = !string.IsNullOrWhiteSpace(request.TipeJaminanId)
            ? request.TipeJaminanId
            : (!string.IsNullOrWhiteSpace(reg.TipeJaminan.TipeJaminanId)
                ? reg.TipeJaminan.TipeJaminanId
                : "00000");

        var kelasId = !string.IsNullOrWhiteSpace(request.KelasId)
            ? request.KelasId
            : (!string.IsNullOrWhiteSpace(reg.Kelas.KelasId)
                ? reg.Kelas.KelasId
                : "3");

        var pasienName = reg.Pasien.PasienName;
        var pasienAlamat = "";
        var pasienAlamat2 = "";
        var pasienKota = "";
        var sex = "";

        if (_pasienRepo != null && !string.IsNullOrWhiteSpace(reg.Pasien.PasienId))
        {
            var pOpt = _pasienRepo.LoadEntity(PasienModel.Key(reg.Pasien.PasienId));
            if (pOpt.HasValue)
            {
                var p = pOpt.Value;
                var alamatArr = p.Person?.Alamat?.Alamat;
                pasienAlamat = (alamatArr != null && alamatArr.Length > 0) ? alamatArr[0] : "";
                pasienAlamat2 = (alamatArr != null && alamatArr.Length > 1) ? alamatArr[1] : "";
                pasienKota = p.Person?.Alamat?.Kota ?? "";
                sex = p.Person?.Gender ?? "";
            }
        }

        var trsDate = request.TransactionDate ?? _tglJamProvider?.Now ?? DateTime.Now;
        var isRanap = request.IsRanap ?? (reg.JenisReg is JenisRegEnum.RegInap or JenisRegEnum.ExternalInap);
        var penjualanId = !string.IsNullOrWhiteSpace(request.PenjualanId)
            ? request.PenjualanId
            : PenjualanModel.GenerateUniqueId();

        var domainItems = new List<PenjualanItemModel>();
        int noUrut = 1;

        foreach (var item in request.Items)
        {
            if (item.IsRacik)
            {
                if (item.RacikComponents == null || item.RacikComponents.Count == 0)
                    throw new ApotekDomainException("Item racikan wajib memiliki minimal satu komponen bahan.");

                var parentBrgId = string.IsNullOrWhiteSpace(item.BrgId) ? "RACIK" : item.BrgId;
                var parentItemId = $"{penjualanId}{noUrut:D3}";
                var racikFee = item.CustomFee ?? _pricingPort.GetBiayaPerResepR(tipeJaminanId, isRanap);
                var racikNilaiKlaim = string.Equals(tipeJaminanId, "JKN00", StringComparison.OrdinalIgnoreCase)
                    ? racikFee
                    : 0m;

                domainItems.Add(PenjualanItemModel.Create(
                    noUrut: noUrut++,
                    penjualanItemId: parentItemId,
                    brgId: parentBrgId,
                    brgName: item.BrgName,
                    satuanId: item.SatuanId,
                    satuanName: item.SatuanName,
                    qty: item.Qty,
                    hargaSatuan: 0m,
                    diskon: 0m,
                    biaya: racikFee,
                    taxProsen: 0m,
                    taxRupiah: 0m,
                    fee: 0m,
                    etiket: item.Etiket,
                    etiketQty: item.EtiketQty,
                    etiketHari: item.EtiketHari,
                    etiketKdPakai: item.EtiketKdPakai,
                    etiketCatatan: item.EtiketCatatan,
                    isRacik: true,
                    isKomponen: false,
                    racikId: "",
                    isBeliBebas: false,
                    nilaiKlaim: racikNilaiKlaim));

                foreach (var comp in item.RacikComponents)
                {
                    var compItemId = $"{penjualanId}{noUrut:D3}";
                    domainItems.Add(BuildPricedLineItem(
                        noUrut: noUrut++,
                        penjualanItemId: compItemId,
                        brgId: comp.BrgId,
                        brgName: comp.BrgName,
                        satuanId: comp.SatuanId,
                        satuanName: comp.SatuanName,
                        qty: comp.Qty,
                        tipeJaminanId: tipeJaminanId,
                        trsDate: trsDate,
                        isRanap: isRanap,
                        customHargaSatuan: comp.CustomHargaSatuan,
                        customDiskon: comp.CustomDiskon,
                        customBiaya: comp.CustomBiaya,
                        customTaxProsen: comp.CustomTaxProsen,
                        fee: 0m,
                        etiket: "",
                        etiketQty: 0m,
                        etiketHari: 0m,
                        etiketKdPakai: "",
                        etiketCatatan: comp.EtiketCatatan,
                        isRacik: false,
                        isKomponen: true,
                        racikId: parentItemId));
                }

                continue;
            }

            var itemId = $"{penjualanId}{noUrut:D3}";
            domainItems.Add(BuildPricedLineItem(
                noUrut: noUrut++,
                penjualanItemId: itemId,
                brgId: item.BrgId,
                brgName: item.BrgName,
                satuanId: item.SatuanId,
                satuanName: item.SatuanName,
                qty: item.Qty,
                tipeJaminanId: tipeJaminanId,
                trsDate: trsDate,
                isRanap: isRanap,
                customHargaSatuan: item.CustomHargaSatuan,
                customDiskon: item.CustomDiskon,
                customBiaya: item.CustomBiaya,
                customTaxProsen: item.CustomTaxProsen,
                fee: item.CustomFee ?? 0m,
                etiket: item.Etiket,
                etiketQty: item.EtiketQty,
                etiketHari: item.EtiketHari,
                etiketKdPakai: item.EtiketKdPakai,
                etiketCatatan: item.EtiketCatatan,
                isRacik: false,
                isKomponen: item.IsKomponen,
                racikId: item.RacikId));
        }

        var pembulatan = request.Pembulatan;
        if (pembulatan == 0)
        {
            var rounding = _pricingPort.CalculateRounding(domainItems.Sum(x => x.Total) - request.DiskonLain + request.BiayaLain);
            pembulatan = rounding.RoundingDifference;
        }

        var model = PenjualanModel.CreateDirect(
            regId: request.RegId,
            pasienName: pasienName,
            dokterId: request.DokterId,
            layananId: request.LayananId,
            tipeJaminanId: tipeJaminanId,
            kelasId: kelasId,
            petugasId: request.UserId,
            penjualanDate: trsDate,
            items: domainItems,
            layananResepId: request.LayananResepId,
            pasienAlamat: pasienAlamat,
            pasienAlamat2: pasienAlamat2,
            pasienKota: pasienKota,
            sex: sex,
            diskonLain: request.DiskonLain,
            biayaLain: request.BiayaLain,
            pembulatan: pembulatan,
            penjualanId: penjualanId);

        using var trans = TransHelper.NewScope();

        if (isRanap)
        {
            var chargeReq = new TrkBillingChargeRequest(
                PenjualanId: model.PenjualanId,
                RegId: request.RegId,
                LayananId: request.LayananId,
                KelasId: kelasId,
                PetugasId: request.UserId,
                TransactionDate: trsDate,
                SubTotal: model.SubTotal,
                Diskon: model.DiskonLain,
                Biaya: model.BiayaLain,
                Tax: model.SumTaxRupiah,
                Total: model.GrandTotal,
                Keterangan: $"Penjualan Farmasi DU Langsung ({model.PenjualanId})");

            var chargeId = _billingChargePort.PostBillingCharge(chargeReq);
            model.SetChargeId(chargeId);
        }

        _penjualanRepo.SaveChanges(model);

        string depoIdToRefresh = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.AntrianId) && request.NoUrut > 0 && _queueEntryRepo != null)
        {
            var entryOpt = _queueEntryRepo.Get(request.AntrianId, request.NoUrut);
            if (entryOpt.HasValue)
            {
                var entry = entryOpt.Value;
                var now = trsDate;

                if (_mappingRepo != null)
                {
                    var existingMapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.JualBebas, model.PenjualanId);
                    if (existingMapping.HasValue)
                    {
                        var m = existingMapping.Value;
                        m.MarkPasienHadir(now);
                        _mappingRepo.Save(m);
                    }
                    else
                    {
                        var m = QueueMappingModel.Create(
                            demandKind: QueueDemandKindEnum.JualBebas,
                            demandId: model.PenjualanId,
                            antrianId: request.AntrianId,
                            noUrut: request.NoUrut,
                            pasienTrackerId: "",
                            mappingMethod: QueueMappingMethodEnum.Manual,
                            mappedBy: request.UserId,
                            mappedAt: now,
                            pasienHadir: true,
                            pasienHadirAt: now);
                        m.MarkPasienHadir(now);
                        _mappingRepo.Save(m);
                    }
                }

                if (string.IsNullOrWhiteSpace(entry.RegId))
                {
                    var bRegId = request.RegId ?? reg.RegId ?? "";
                    var bPasienId = reg.Pasien?.PasienId ?? "";
                    if (!string.IsNullOrWhiteSpace(bRegId) || !string.IsNullOrWhiteSpace(bPasienId))
                    {
                        entry.AssignRegistration(bRegId, bPasienId);
                    }
                }

                if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.DILEWATI)
                {
                    entry.StartServicePenerimaan(now);
                    _trackerPort?.ServeOnce(entry.AntrianId, entry.NoUrut, "-", model.PenjualanId, now);
                }

                if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.PENERIMAAN or ApotekPhaseEnum.DILEWATI)
                {
                    entry.TransitionToPenyiapan();
                }

                _queueEntryRepo.SaveChanges(entry);

                var spOpt = _servicePointRepo?.Get(entry.ServicePointId);
                if (spOpt?.HasValue == true)
                    depoIdToRefresh = spOpt.Value.Value.LayananId;
            }
        }

        trans.Complete();

        if (_publisher != null && !string.IsNullOrWhiteSpace(request.AntrianId))
        {
            await _publisher.PublishWorklistRefresh(depoIdToRefresh, cancellationToken);
        }

        return model.PenjualanId;
    }

    private PenjualanItemModel BuildPricedLineItem(
        int noUrut,
        string penjualanItemId,
        string brgId,
        string brgName,
        string satuanId,
        string satuanName,
        decimal qty,
        string tipeJaminanId,
        DateTime trsDate,
        bool isRanap,
        decimal? customHargaSatuan,
        decimal? customDiskon,
        decimal? customBiaya,
        decimal? customTaxProsen,
        decimal fee,
        string etiket,
        decimal etiketQty,
        decimal etiketHari,
        string etiketKdPakai,
        string etiketCatatan,
        bool isRacik,
        bool isKomponen,
        string racikId)
    {
        TrkTarifItemPricingResult pricing;
        try
        {
            pricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                BrgId: brgId,
                TipeJaminanId: tipeJaminanId,
                TransactionDate: trsDate,
                Qty: qty,
                SatuanId: satuanId,
                IsRanap: isRanap));
        }
        catch (Exception ex) when (ex is HnaNotFoundException or KeyNotFoundException)
        {
            if (customHargaSatuan == null)
            {
                throw new ApotekDomainException(
                    $"Harga jual tidak tersedia untuk barang '{brgId}' - {brgName}. " +
                    $"Tetapkan Harga Jual Fix atau terbitkan batch HNA terlebih dahulu.");
            }

            pricing = new TrkTarifItemPricingResult(
                BrgId: brgId,
                TipeHargaId: tipeJaminanId,
                HargaSatuan: customHargaSatuan.Value,
                DiskonPersen: 0m,
                BiayaPerObat_r: 0m,
                BiayaPerResep_R: 0m,
                HnaApplied: 0m,
                MarginPersenApplied: 0m,
                IsFixedPriceApplied: false,
                IsHetCapped: false,
                HetNominal: 0m);
        }

        var hargaSatuan = customHargaSatuan ?? pricing.HargaSatuan;
        var diskon = customDiskon ?? Math.Round(qty * hargaSatuan * pricing.DiskonPersen / 100m, 2);
        var biaya = customBiaya ?? pricing.BiayaPerObat_r;
        var taxProsen = _pricingPort.GetTaxPersen(tipeJaminanId, isRanap);
        var subTotal = (qty * hargaSatuan) - diskon;
        var taxRupiah = taxProsen > 0m ? Math.Round(subTotal * taxProsen / 100m, 2) : 0m;
        var nilaiKlaim = string.Equals(tipeJaminanId, "JKN00", StringComparison.OrdinalIgnoreCase)
            ? (subTotal + biaya + taxRupiah + fee)
            : 0m;

        return PenjualanItemModel.Create(
            noUrut: noUrut,
            penjualanItemId: penjualanItemId,
            brgId: brgId,
            brgName: brgName,
            satuanId: satuanId,
            satuanName: satuanName,
            qty: qty,
            hargaSatuan: hargaSatuan,
            diskon: diskon,
            biaya: biaya,
            taxProsen: taxProsen,
            taxRupiah: taxRupiah,
            fee: fee,
            etiket: etiket,
            etiketQty: etiketQty,
            etiketHari: etiketHari,
            etiketKdPakai: etiketKdPakai,
            etiketCatatan: etiketCatatan,
            isRacik: isRacik,
            isKomponen: isKomponen,
            racikId: racikId,
            isBeliBebas: false,
            nilaiKlaim: nilaiKlaim);
    }
}

/// <summary>
/// Handler pembentukan tagihan Jenis 3 (Penjualan Bebas Walk-in OTC Tanpa Registrasi).
/// </summary>
public class PenjualanCreateWalkInHandler : IRequestHandler<PenjualanCreateWalkInCmd, string>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly ITrkTarifPricingPort _pricingPort;
    private readonly IAptAuthorizationPolicy _auth;
    private readonly IPharmacyQueueMappingRepo? _mappingRepo;
    private readonly IApotekQueueEntryRepo? _queueEntryRepo;
    private readonly IPharmacyQueuePublisher? _publisher;
    private readonly ITrackerPharmacyPort? _trackerPort;
    private readonly IPharmacyServicePointRepo? _servicePointRepo;

    public PenjualanCreateWalkInHandler(
        IPenjualanRepo penjualanRepo,
        ITrkTarifPricingPort pricingPort,
        IAptAuthorizationPolicy auth,
        IPharmacyQueueMappingRepo? mappingRepo = null,
        IApotekQueueEntryRepo? queueEntryRepo = null,
        IPharmacyQueuePublisher? publisher = null,
        ITrackerPharmacyPort? trackerPort = null,
        IPharmacyServicePointRepo? servicePointRepo = null)
    {
        _penjualanRepo = penjualanRepo;
        _pricingPort = pricingPort;
        _auth = auth;
        _mappingRepo = mappingRepo;
        _queueEntryRepo = queueEntryRepo;
        _publisher = publisher;
        _trackerPort = trackerPort;
        _servicePointRepo = servicePointRepo;
    }

    public async Task<string> Handle(PenjualanCreateWalkInCmd request, CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PenjualanCreateWalkInCmd), request.UserId);
        Guard.Against.NullOrWhiteSpace(request.PembeliName, nameof(request.PembeliName));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));

        if (request.Items == null || request.Items.Count == 0)
            throw new ApotekDomainException("Penjualan walk-in bebas wajib memiliki minimal satu baris item.");

        var trsDate = request.TransactionDate ?? DateTime.Now;
        var penjualanId = !string.IsNullOrWhiteSpace(request.PenjualanId)
            ? request.PenjualanId
            : PenjualanModel.GenerateUniqueId();

        var domainItems = new List<PenjualanItemModel>();
        int noUrut = 1;

        foreach (var item in request.Items)
        {
            if (item.IsRacik)
            {
                if (item.RacikComponents == null || item.RacikComponents.Count == 0)
                    throw new ApotekDomainException("Item racikan wajib memiliki minimal satu komponen bahan.");
                var parentBrgId = string.IsNullOrWhiteSpace(item.BrgId) ? "RACIK" : item.BrgId;
                var parentItemId = $"{penjualanId}{noUrut:D3}";
                var racikFee = item.CustomFee ?? _pricingPort.GetBiayaPerResepR("00000", false);

                domainItems.Add(PenjualanItemModel.Create(
                    noUrut: noUrut++,
                    penjualanItemId: parentItemId,
                    brgId: parentBrgId,
                    brgName: item.BrgName,
                    satuanId: item.SatuanId,
                    satuanName: item.SatuanName,
                    qty: item.Qty,
                    hargaSatuan: 0m,
                    diskon: 0m,
                    biaya: racikFee,
                    taxProsen: 0m,
                    taxRupiah: 0m,
                    fee: 0m,
                    etiket: item.Etiket,
                    etiketQty: item.EtiketQty,
                    etiketHari: item.EtiketHari,
                    etiketKdPakai: item.EtiketKdPakai,
                    etiketCatatan: item.EtiketCatatan,
                    isRacik: true,
                    isKomponen: false,
                    racikId: "",
                    isBeliBebas: true,
                    nilaiKlaim: 0m));

                foreach (var comp in item.RacikComponents)
                {
                    var compPricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                        BrgId: comp.BrgId,
                        TipeJaminanId: "00000",
                        TransactionDate: trsDate,
                        Qty: comp.Qty,
                        SatuanId: comp.SatuanId));

                    var compHarga = comp.CustomHargaSatuan ?? compPricing.HargaSatuan;
                    var compDiskon = comp.CustomDiskon ?? Math.Round(comp.Qty * compHarga * compPricing.DiskonPersen / 100m, 2);
                    var compBiaya = comp.CustomBiaya ?? compPricing.BiayaPerObat_r;
                    var compTaxProsen = _pricingPort.GetTaxPersen("00000", false);
                    var compItemId = $"{penjualanId}{noUrut:D3}";

                    domainItems.Add(PenjualanItemModel.Create(
                        noUrut: noUrut++,
                        penjualanItemId: compItemId,
                        brgId: comp.BrgId,
                        brgName: comp.BrgName,
                        satuanId: comp.SatuanId,
                        satuanName: comp.SatuanName,
                        qty: comp.Qty,
                        hargaSatuan: compHarga,
                        diskon: compDiskon,
                        biaya: compBiaya,
                        taxProsen: compTaxProsen,
                        taxRupiah: 0m,
                        fee: 0m,
                        etiket: "",
                        etiketQty: 0m,
                        etiketHari: 0m,
                        etiketKdPakai: "",
                        etiketCatatan: comp.EtiketCatatan,
                        isRacik: false,
                        isKomponen: true,
                        racikId: parentItemId,
                        isBeliBebas: true,
                        nilaiKlaim: 0m));
                }

                continue;
            }

            var pricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                BrgId: item.BrgId,
                TipeJaminanId: "00000",
                TransactionDate: trsDate,
                Qty: item.Qty,
                SatuanId: item.SatuanId));

            var hargaSatuan = item.CustomHargaSatuan ?? pricing.HargaSatuan;
            var diskon = item.CustomDiskon ?? Math.Round(item.Qty * hargaSatuan * pricing.DiskonPersen / 100m, 2);
            var biaya = item.CustomBiaya ?? pricing.BiayaPerObat_r;
            var fee = item.CustomFee ?? (item.IsRacik ? pricing.BiayaPerResep_R : 0m);
            var taxProsen = _pricingPort.GetTaxPersen("00000", false);

            var itemId = $"{penjualanId}{noUrut:D3}";
            var lineItem = PenjualanItemModel.Create(
                noUrut: noUrut++,
                penjualanItemId: itemId,
                brgId: item.BrgId,
                brgName: item.BrgName,
                satuanId: item.SatuanId,
                satuanName: item.SatuanName,
                qty: item.Qty,
                hargaSatuan: hargaSatuan,
                diskon: diskon,
                biaya: biaya,
                taxProsen: taxProsen,
                taxRupiah: 0m,
                fee: fee,
                etiket: item.Etiket,
                etiketQty: item.EtiketQty,
                etiketHari: item.EtiketHari,
                etiketKdPakai: item.EtiketKdPakai,
                etiketCatatan: item.EtiketCatatan,
                isRacik: item.IsRacik,
                isKomponen: item.IsKomponen,
                racikId: item.RacikId,
                isBeliBebas: true,
                nilaiKlaim: 0m);

            domainItems.Add(lineItem);
        }

        var pembulatan = request.Pembulatan;
        if (pembulatan == 0)
        {
            var rounding = _pricingPort.CalculateRounding(domainItems.Sum(x => x.Total) - request.DiskonLain + request.BiayaLain);
            pembulatan = rounding.RoundingDifference;
        }

        var model = PenjualanModel.CreateWalkIn(
            pembeliName: request.PembeliName,
            pembeliAlamat: request.PembeliAlamat,
            layananId: request.LayananId,
            petugasId: request.UserId,
            penjualanDate: trsDate,
            items: domainItems,
            pembeliKota: request.PembeliKota,
            sex: request.Sex,
            diskonLain: request.DiskonLain,
            biayaLain: request.BiayaLain,
            pembulatan: pembulatan,
            penjualanId: penjualanId);

        using var trans = TransHelper.NewScope();

        _penjualanRepo.SaveChanges(model);

        string depoIdToRefresh = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.AntrianId) && request.NoUrut > 0 && _queueEntryRepo != null)
        {
            var entryOpt = _queueEntryRepo.Get(request.AntrianId, request.NoUrut);
            if (entryOpt.HasValue)
            {
                var entry = entryOpt.Value;
                var now = trsDate;

                if (_mappingRepo != null)
                {
                    var existingMapping = _mappingRepo.GetByDemand(QueueDemandKindEnum.JualBebas, model.PenjualanId);
                    if (existingMapping.HasValue)
                    {
                        var m = existingMapping.Value;
                        m.MarkPasienHadir(now);
                        _mappingRepo.Save(m);
                    }
                    else
                    {
                        var m = QueueMappingModel.Create(
                            demandKind: QueueDemandKindEnum.JualBebas,
                            demandId: model.PenjualanId,
                            antrianId: request.AntrianId,
                            noUrut: request.NoUrut,
                            pasienTrackerId: "",
                            mappingMethod: QueueMappingMethodEnum.Manual,
                            mappedBy: request.UserId,
                            mappedAt: now,
                            pasienHadir: true,
                            pasienHadirAt: now);
                        m.MarkPasienHadir(now);
                        _mappingRepo.Save(m);
                    }
                }

                if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.DILEWATI)
                {
                    entry.StartServicePenerimaan(now);
                    _trackerPort?.ServeOnce(entry.AntrianId, entry.NoUrut, "-", model.PenjualanId, now);
                }

                if (entry.ApotekPhase is ApotekPhaseEnum.TAKEN or ApotekPhaseEnum.PENERIMAAN or ApotekPhaseEnum.DILEWATI)
                {
                    entry.TransitionToPenyiapan();
                }

                _queueEntryRepo.SaveChanges(entry);

                var spOpt = _servicePointRepo?.Get(entry.ServicePointId);
                if (spOpt?.HasValue == true)
                    depoIdToRefresh = spOpt.Value.Value.LayananId;
            }
        }

        trans.Complete();

        if (_publisher != null && !string.IsNullOrWhiteSpace(request.AntrianId))
        {
            await _publisher.PublishWorklistRefresh(depoIdToRefresh, cancellationToken);
        }

        return model.PenjualanId;
    }
}

/// <summary>
/// Handler pembatalan penjualan (Soft-Void) dengan penegakan izin ADR-APT-003.
/// </summary>
public class PenjualanVoidHandler : IRequestHandler<PenjualanVoidCmd, Unit>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly ITataRekeningInvoicePermissionPort _permissionPort;
    private readonly ITrkBillingChargePort _billingChargePort;
    private readonly IAptAuthorizationPolicy _auth;
    private readonly IRegistrasiStatusPort? _registrasiStatusPort;

    public PenjualanVoidHandler(
        IPenjualanRepo penjualanRepo,
        ITataRekeningInvoicePermissionPort permissionPort,
        ITrkBillingChargePort billingChargePort,
        IAptAuthorizationPolicy auth,
        IRegistrasiStatusPort? registrasiStatusPort = null)
    {
        _penjualanRepo = penjualanRepo;
        _permissionPort = permissionPort;
        _billingChargePort = billingChargePort;
        _auth = auth;
        _registrasiStatusPort = registrasiStatusPort;
    }

    public Task<Unit> Handle(PenjualanVoidCmd request, CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PenjualanVoidCmd), request.UserId);
        Guard.Against.NullOrWhiteSpace(request.PenjualanId, nameof(request.PenjualanId));
        Guard.Against.NullOrWhiteSpace(request.Reason, nameof(request.Reason));

        var modelOpt = _penjualanRepo.LoadEntity(new PenjualanKey(request.PenjualanId));
        if (!modelOpt.HasValue)
            throw new KeyNotFoundException($"Transaksi penjualan '{request.PenjualanId}' tidak ditemukan.");

        var model = modelOpt.Value;
        var allowsVoid = _permissionPort.AllowsVoid(model);
        var isRegKeluar = !string.IsNullOrWhiteSpace(model.RegId)
            && (_registrasiStatusPort?.IsRegKeluar(model.RegId) ?? false);
        var voidAt = request.VoidAt ?? DateTime.Now;

        // Domain method memeriksa TglSerah, allowsVoid & isRegKeluar dan menerapkan soft-void pada header & detail
        model.Void(request.UserId, voidAt, request.Reason, allowsVoid, isRegKeluar);

        using var scope = new TransactionScope(
            TransactionScopeOption.Required,
            TransactionScopeAsyncFlowOption.Enabled);

        // Jika terdapat link pembebanan billing rawat inap, picu pembatalan di Tata Rekening
        if (!string.IsNullOrWhiteSpace(model.TrsChargeId))
        {
            _billingChargePort.CancelBillingCharge(model.TrsChargeId, request.UserId, request.Reason);
        }

        _penjualanRepo.SaveChanges(model);
        scope.Complete();

        return Task.FromResult(Unit.Value);
    }
}

/// <summary>
/// Handler pembaruan informasi serah terima obat fisik (Hook downstream Dispensing).
/// </summary>
public class PenjualanUpdateHandoverInfoHandler : IRequestHandler<PenjualanUpdateHandoverInfoCmd, Unit>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly IAptAuthorizationPolicy _auth;

    public PenjualanUpdateHandoverInfoHandler(
        IPenjualanRepo penjualanRepo,
        IAptAuthorizationPolicy auth)
    {
        _penjualanRepo = penjualanRepo;
        _auth = auth;
    }

    public Task<Unit> Handle(PenjualanUpdateHandoverInfoCmd request, CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PenjualanUpdateHandoverInfoCmd), request.UserId);
        Guard.Against.NullOrWhiteSpace(request.PenjualanId, nameof(request.PenjualanId));
        Guard.Against.NullOrWhiteSpace(request.PetugasSerah, nameof(request.PetugasSerah));
        Guard.Against.NullOrWhiteSpace(request.TrsMutasiId, nameof(request.TrsMutasiId));

        var modelOpt = _penjualanRepo.LoadEntity(new PenjualanKey(request.PenjualanId));
        if (!modelOpt.HasValue)
            throw new KeyNotFoundException($"Transaksi penjualan '{request.PenjualanId}' tidak ditemukan.");

        var model = modelOpt.Value;
        model.UpdateHandoverInfo(request.TglSerah, request.JamSerah, request.PetugasSerah, request.TrsMutasiId);

        _penjualanRepo.SaveChanges(model);
        return Task.FromResult(Unit.Value);
    }
}

/// <summary>
/// Handler pembaruan in-place transaksi penjualan farmasi dengan validasi mutabilitas,
/// pelestarian harga snapshot pada item eksisting, dan sinkronisasi ta_trs_billing.
/// </summary>
public class PenjualanUpdateHandler : IRequestHandler<PenjualanUpdateCmd, PenjualanDetailResponse>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly ITataRekeningInvoicePermissionPort _permissionPort;
    private readonly ITrkTarifPricingPort _pricingPort;
    private readonly ITrkBillingChargePort _billingChargePort;
    private readonly IAptAuthorizationPolicy _auth;
    private readonly IRegRepo? _regRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IRegistrasiStatusPort? _registrasiStatusPort;

    public PenjualanUpdateHandler(
        IPenjualanRepo penjualanRepo,
        ITataRekeningInvoicePermissionPort permissionPort,
        ITrkTarifPricingPort pricingPort,
        ITrkBillingChargePort billingChargePort,
        IAptAuthorizationPolicy auth,
        IRegRepo? regRepo = null,
        ITglJamProvider? tglJamProvider = null,
        IRegistrasiStatusPort? registrasiStatusPort = null)
    {
        _penjualanRepo = penjualanRepo;
        _permissionPort = permissionPort;
        _pricingPort = pricingPort;
        _billingChargePort = billingChargePort;
        _auth = auth;
        _regRepo = regRepo;
        _tglJamProvider = tglJamProvider;
        _registrasiStatusPort = registrasiStatusPort;
    }

    public async Task<PenjualanDetailResponse> Handle(PenjualanUpdateCmd request, CancellationToken cancellationToken)
    {
        _auth.AssertCommandAllowed(nameof(PenjualanUpdateCmd), request.UserId);
        Guard.Against.NullOrWhiteSpace(request.PenjualanId, nameof(request.PenjualanId));

        if (request.Items == null || request.Items.Count == 0)
            throw new ApotekDomainException("Transaksi penjualan wajib memiliki minimal satu baris item.");

        var modelOpt = _penjualanRepo.LoadEntity(new PenjualanKey(request.PenjualanId));
        if (!modelOpt.HasValue)
            throw new KeyNotFoundException($"Transaksi penjualan '{request.PenjualanId}' tidak ditemukan.");

        var model = modelOpt.Value;
        var allowsModification = _permissionPort.AllowsModification(model.TrsChargeId);
        var isRegKeluar = !string.IsNullOrWhiteSpace(model.RegId)
            && (_registrasiStatusPort?.IsRegKeluar(model.RegId) ?? false);

        if (!model.CanBeModified(allowsModification, isRegKeluar))
        {
            model.Update(Array.Empty<PenjualanItemModel>(), allowsModification, isRegKeluar: isRegKeluar);
        }

        var isRanap = !string.IsNullOrWhiteSpace(model.TrsChargeId);
        if (!isRanap && _regRepo != null && !string.IsNullOrWhiteSpace(model.RegId))
        {
            var regOpt = _regRepo.LoadEntity(RegModel.Key(model.RegId));
            if (regOpt.HasValue)
                isRanap = regOpt.Value.JenisReg is JenisRegEnum.RegInap or JenisRegEnum.ExternalInap;
        }

        var tipeJaminanId = string.IsNullOrWhiteSpace(model.TipeJaminanId) ? "00000" : model.TipeJaminanId;
        var pricingDate = _tglJamProvider?.Now ?? model.PenjualanDate;
        var domainItems = new List<PenjualanItemModel>();
        int noUrut = 1;

        foreach (var item in request.Items)
        {
            if (item.IsRacik)
            {
                if (item.RacikComponents == null || item.RacikComponents.Count == 0)
                    throw new ApotekDomainException("Item racikan wajib memiliki minimal satu komponen bahan.");

                var parentBrgId = string.IsNullOrWhiteSpace(item.BrgId) ? "RACIK" : item.BrgId;
                var parentItemId = $"{model.PenjualanId}{noUrut:D3}";
                var racikFee = item.CustomFee ?? _pricingPort.GetBiayaPerResepR(tipeJaminanId, isRanap);
                var racikNilaiKlaim = string.Equals(tipeJaminanId, "JKN00", StringComparison.OrdinalIgnoreCase)
                    ? racikFee
                    : 0m;

                domainItems.Add(PenjualanItemModel.Create(
                    noUrut: noUrut++,
                    penjualanItemId: parentItemId,
                    brgId: parentBrgId,
                    brgName: item.BrgName,
                    satuanId: item.SatuanId,
                    satuanName: item.SatuanName,
                    qty: item.Qty,
                    hargaSatuan: 0m,
                    diskon: 0m,
                    biaya: racikFee,
                    taxProsen: 0m,
                    taxRupiah: 0m,
                    fee: 0m,
                    etiket: item.Etiket,
                    etiketQty: item.EtiketQty,
                    etiketHari: item.EtiketHari,
                    etiketKdPakai: item.EtiketKdPakai,
                    etiketCatatan: item.EtiketCatatan,
                    isRacik: true,
                    isKomponen: false,
                    racikId: "",
                    isBeliBebas: model.JenisPenjualan == JenisPenjualanEnum.WalkInOTC,
                    nilaiKlaim: racikNilaiKlaim));

                foreach (var comp in item.RacikComponents)
                {
                    var compItemId = $"{model.PenjualanId}{noUrut:D3}";
                    domainItems.Add(BuildUpdatedLineItem(
                        noUrut: noUrut++,
                        penjualanItemId: compItemId,
                        brgId: comp.BrgId,
                        brgName: comp.BrgName,
                        satuanId: comp.SatuanId,
                        satuanName: comp.SatuanName,
                        qty: comp.Qty,
                        tipeJaminanId: tipeJaminanId,
                        pricingDate: pricingDate,
                        isRanap: isRanap,
                        customHargaSatuan: comp.CustomHargaSatuan,
                        customDiskon: comp.CustomDiskon,
                        customBiaya: comp.CustomBiaya,
                        customTaxProsen: comp.CustomTaxProsen,
                        fee: 0m,
                        etiket: "",
                        etiketQty: 0m,
                        etiketHari: 0m,
                        etiketKdPakai: "",
                        etiketCatatan: comp.EtiketCatatan,
                        isRacik: false,
                        isKomponen: true,
                        racikId: parentItemId,
                        isBeliBebas: model.JenisPenjualan == JenisPenjualanEnum.WalkInOTC));
                }

                continue;
            }

            var itemId = $"{model.PenjualanId}{noUrut:D3}";
            domainItems.Add(BuildUpdatedLineItem(
                noUrut: noUrut++,
                penjualanItemId: itemId,
                brgId: item.BrgId,
                brgName: item.BrgName,
                satuanId: item.SatuanId,
                satuanName: item.SatuanName,
                qty: item.Qty,
                tipeJaminanId: tipeJaminanId,
                pricingDate: pricingDate,
                isRanap: isRanap,
                customHargaSatuan: item.CustomHargaSatuan,
                customDiskon: item.CustomDiskon,
                customBiaya: item.CustomBiaya,
                customTaxProsen: item.CustomTaxProsen,
                fee: item.CustomFee ?? 0m,
                etiket: item.Etiket,
                etiketQty: item.EtiketQty,
                etiketHari: item.EtiketHari,
                etiketKdPakai: item.EtiketKdPakai,
                etiketCatatan: item.EtiketCatatan,
                isRacik: false,
                isKomponen: item.IsKomponen,
                racikId: item.RacikId,
                isBeliBebas: model.JenisPenjualan == JenisPenjualanEnum.WalkInOTC));
        }

        model.Update(
            items: domainItems,
            tataRekeningAllows: allowsModification,
            dokterId: request.DokterId,
            pasienName: request.PasienName,
            pasienAlamat: request.PasienAlamat,
            pasienKota: request.PasienKota,
            sex: request.Sex,
            diskonLain: request.DiskonLain,
            biayaLain: request.BiayaLain,
            pembulatan: request.Pembulatan,
            isRegKeluar: isRegKeluar);

        using var trans = TransHelper.NewScope();
        _penjualanRepo.SaveChanges(model);

        if (!string.IsNullOrWhiteSpace(model.TrsChargeId))
        {
            var chargeReq = new TrkBillingChargeRequest(
                PenjualanId: model.PenjualanId,
                RegId: model.RegId,
                LayananId: model.LayananId,
                KelasId: model.KelasId,
                PetugasId: request.UserId,
                TransactionDate: pricingDate,
                SubTotal: model.SumSubTotal,
                Diskon: model.DiskonLain,
                Biaya: model.BiayaLain + model.SumBiaya,
                Tax: model.SumTaxRupiah,
                Total: model.GrandTotal,
                Keterangan: $"Penjualan Farmasi ({model.PenjualanId})");

            await _billingChargePort.UpdateBillingChargeAsync(model.TrsChargeId, chargeReq, cancellationToken);
        }

        trans.Complete();

        return PenjualanDetailResponse.FromModel(model, isBillingClosed: false, isRegKeluar: false);
    }

    private PenjualanItemModel BuildUpdatedLineItem(
        int noUrut,
        string penjualanItemId,
        string brgId,
        string brgName,
        string satuanId,
        string satuanName,
        decimal qty,
        string tipeJaminanId,
        DateTime pricingDate,
        bool isRanap,
        decimal? customHargaSatuan,
        decimal? customDiskon,
        decimal? customBiaya,
        decimal? customTaxProsen,
        decimal fee,
        string etiket,
        decimal etiketQty,
        decimal etiketHari,
        string etiketKdPakai,
        string etiketCatatan,
        bool isRacik,
        bool isKomponen,
        string racikId,
        bool isBeliBebas)
    {
        decimal hargaSatuan;
        decimal diskon;
        decimal biaya;
        decimal taxProsen;

        if (customHargaSatuan.HasValue)
        {
            hargaSatuan = customHargaSatuan.Value;
            diskon = customDiskon ?? 0m;
            biaya = customBiaya ?? 0m;
            taxProsen = customTaxProsen ?? _pricingPort.GetTaxPersen(tipeJaminanId, isRanap);
        }
        else
        {
            TrkTarifItemPricingResult pricing;
            try
            {
                pricing = _pricingPort.CalculateItemPrice(new TrkTarifItemPricingRequest(
                    BrgId: brgId,
                    TipeJaminanId: tipeJaminanId,
                    TransactionDate: pricingDate,
                    Qty: qty,
                    SatuanId: satuanId,
                    IsRanap: isRanap));
            }
            catch (Exception ex) when (ex is HnaNotFoundException or KeyNotFoundException)
            {
                throw new ApotekDomainException(
                    $"Harga jual tidak tersedia untuk barang '{brgId}' - {brgName}. " +
                    $"Tetapkan Harga Jual Fix atau terbitkan batch HNA terlebih dahulu.");
            }

            hargaSatuan = pricing.HargaSatuan;
            diskon = customDiskon ?? Math.Round(qty * hargaSatuan * pricing.DiskonPersen / 100m, 2);
            biaya = customBiaya ?? pricing.BiayaPerObat_r;
            taxProsen = _pricingPort.GetTaxPersen(tipeJaminanId, isRanap);
        }

        var subTotal = (qty * hargaSatuan) - diskon;
        var taxRupiah = taxProsen > 0m ? Math.Round(subTotal * taxProsen / 100m, 2) : 0m;
        var nilaiKlaim = string.Equals(tipeJaminanId, "JKN00", StringComparison.OrdinalIgnoreCase)
            ? (subTotal + biaya + taxRupiah + fee)
            : 0m;

        return PenjualanItemModel.Create(
            noUrut: noUrut,
            penjualanItemId: penjualanItemId,
            brgId: brgId,
            brgName: brgName,
            satuanId: satuanId,
            satuanName: satuanName,
            qty: qty,
            hargaSatuan: hargaSatuan,
            diskon: diskon,
            biaya: biaya,
            taxProsen: taxProsen,
            taxRupiah: taxRupiah,
            fee: fee,
            etiket: etiket,
            etiketQty: etiketQty,
            etiketHari: etiketHari,
            etiketKdPakai: etiketKdPakai,
            etiketCatatan: etiketCatatan,
            isRacik: isRacik,
            isKomponen: isKomponen,
            racikId: racikId,
            isBeliBebas: isBeliBebas,
            nilaiKlaim: nilaiKlaim);
    }
}

#endregion
