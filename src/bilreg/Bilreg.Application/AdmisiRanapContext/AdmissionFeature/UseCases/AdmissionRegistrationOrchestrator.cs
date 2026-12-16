using System.ComponentModel.DataAnnotations;
using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.AdmisiContext.RujukanFeature;
using Bilreg.Application.AdmisiRanapContext;
using Bilreg.Application.AdmisiRanapContext.InpatientOrderFeature;
using Bilreg.Application.AdmisiRanapContext.Integration;
using Bilreg.Application.AdmisiRanapContext.OpnameRequestFeature;
using Bilreg.Application.AdmisiRanapContext.ReservationFeature;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.PasienContext.PasienFeature;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.AdmisiRanapContext.AdmissionFeature;
using Bilreg.Domain.AdmisiRanapContext.InpatientOrderFeature;
using Bilreg.Domain.AdmisiRanapContext.OpnameRequestFeature;
using Bilreg.Domain.AdmisiRanapContext.ReservationFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Application.BedUsageContext.WaitingListFeature;
using Bilreg.Application.BedUsageContext.WardCockpitFeature;
using Bilreg.Domain.BedUsageContext.WaitingListFeature;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.AdmisiRanapContext.AdmissionFeature.UseCases;

public record AdmissionRegistrationData(
    string TipeJaminanId,
    string CaraMasukDkId,
    string ProsedurMasukInapId,
    string? RujukanId,
    string DokterId,
    string PesertaJaminanId,
    string? JenisInapId = null,
    string? RegIbuId = null,
    bool IsBbl = false,
    string? fs_reg_ibu = null,
    string? fs_kd_jenis_inap = null) :
    ITipeJaminanKey, ICaraMasukDkKey, IProsedurMasukInapKey
{
    public string? EffectiveRegIbuId => !string.IsNullOrWhiteSpace(RegIbuId) ? RegIbuId : fs_reg_ibu;
    public string? EffectiveJenisInapId => !string.IsNullOrWhiteSpace(JenisInapId) ? JenisInapId : fs_kd_jenis_inap;
}

public interface IAdmissionRegistrationOrchestrator
{
    Task<AdmProcessAdmissionResponse> ProcessOpnameRequest(
        AdmProcessOpnameRequestCmd request, CancellationToken cancellationToken);

    Task<AdmProcessAdmissionResponse> ProcessReservation(
        AdmProcessReservationCmd request, CancellationToken cancellationToken);

    Task<AdmProcessAdmissionResponse> ProcessDirectAdmission(
        AdmProcessDirectAdmissionCmd request, CancellationToken cancellationToken);

    Task<AdmProcessAdmissionResponse> ProcessInpatientOrder(
        AdmProcessInpatientOrderCmd request, CancellationToken cancellationToken);
}

public class AdmissionRegistrationOrchestrator : IAdmissionRegistrationOrchestrator
{
    private const string BAYAR_SENDIRI = "1";

    private readonly IAdmissionRepo _admissionRepo;
    private readonly IOpnameRequestRepo _opnameRequestRepo;
    private readonly IReservationRepo _reservationRepo;
    private readonly IInpatientOrderRepo? _inpatientOrderRepo;
    private readonly IWardAccommodationGateway _wardGateway;
    private readonly IBangsalRepo _bangsalRepo;
    private readonly IPasienRepo _pasienRepo;
    private readonly ITipeJaminanRepo _tipeJaminanRepo;
    private readonly IPolisRepo _polisRepo;
    private readonly ICaraMasukDkRepo _caraMasukRepo;
    private readonly IRujukanRepo _rujukanRepo;
    private readonly IPpaRepo _ppaRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IProsedureMasukInapRepo _prosedurMasukInapRepo;
    private readonly IRegFactory _regFactory;
    private readonly IRegRepo _regRepo;
    private readonly IRegInapRepo _regInapRepo;
    private readonly IRegAktifRepo _regAktifRepo;
    private readonly IRegDal _regDal;
    private readonly IAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IAdmisiEventPublisher _publisher;
    private readonly IWaitingListRepo _waitingListRepo;
    private readonly IPasienTrackerInpatientCoordinator _trackerCoordinator;
    private readonly IWardCockpitEventPublisher _wardCockpitEventPublisher;
    private readonly IEmrOpnameRequestGateway? _emrOpnameGateway;
    private readonly ILogger<AdmissionRegistrationOrchestrator> _logger;

    public AdmissionRegistrationOrchestrator(
        IAdmissionRepo admissionRepo,
        IOpnameRequestRepo opnameRequestRepo,
        IReservationRepo reservationRepo,
        IWardAccommodationGateway wardGateway,
        IBangsalRepo bangsalRepo,
        IPasienRepo pasienRepo,
        ITipeJaminanRepo tipeJaminanRepo,
        IPolisRepo polisRepo,
        ICaraMasukDkRepo caraMasukRepo,
        IRujukanRepo rujukanRepo,
        IPpaRepo ppaRepo,
        ILayananRepo layananRepo,
        IProsedureMasukInapRepo prosedurMasukInapRepo,
        IRegFactory regFactory,
        IRegRepo regRepo,
        IRegInapRepo regInapRepo,
        IRegAktifRepo regAktifRepo,
        IAuditRepo auditRepo,
        ITglJamProvider tglJamProvider,
        IAdmisiEventPublisher publisher,
        IWaitingListRepo waitingListRepo,
        IPasienTrackerInpatientCoordinator trackerCoordinator,
        IRegDal? regDal = null,
        ILogger<AdmissionRegistrationOrchestrator>? logger = null,
        IInpatientOrderRepo? inpatientOrderRepo = null,
        IWardCockpitEventPublisher? wardCockpitEventPublisher = null,
        IEmrOpnameRequestGateway? emrOpnameGateway = null)
    {
        _admissionRepo = admissionRepo;
        _opnameRequestRepo = opnameRequestRepo;
        _reservationRepo = reservationRepo;
        _wardGateway = wardGateway;
        _bangsalRepo = bangsalRepo;
        _pasienRepo = pasienRepo;
        _tipeJaminanRepo = tipeJaminanRepo;
        _polisRepo = polisRepo;
        _caraMasukRepo = caraMasukRepo;
        _rujukanRepo = rujukanRepo;
        _ppaRepo = ppaRepo;
        _layananRepo = layananRepo;
        _prosedurMasukInapRepo = prosedurMasukInapRepo;
        _regFactory = regFactory;
        _regRepo = regRepo;
        _regInapRepo = regInapRepo;
        _regAktifRepo = regAktifRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
        _publisher = publisher;
        _waitingListRepo = waitingListRepo;
        _trackerCoordinator = trackerCoordinator ?? throw new ArgumentNullException(nameof(trackerCoordinator));
        _regDal = regDal!;
        _logger = logger ?? NullLogger<AdmissionRegistrationOrchestrator>.Instance;
        _inpatientOrderRepo = inpatientOrderRepo;
        _wardCockpitEventPublisher = wardCockpitEventPublisher ?? new NullWardCockpitEventPublisher();
        _emrOpnameGateway = emrOpnameGateway;
    }

    public async Task<AdmProcessAdmissionResponse> ProcessOpnameRequest(
        AdmProcessOpnameRequestCmd request, CancellationToken cancellationToken)
    {
        ValidateRequest(request.OpnameRequestId, request.KelasDkId, request.BangsalId,
            request.UserId, request.Registration, request.IsBbl);
        var occurredAt = _tglJamProvider.Now;

        var orderMaybe = _inpatientOrderRepo?.LoadEntity(InpatientOrderModel.Key(request.OpnameRequestId))
            ?? MayBe<InpatientOrderModel>.None;

        if (orderMaybe.HasValue)
        {
            var order = orderMaybe.Value;
            if (order.OrderStatus != InpatientOrderStatusEnum.Requested && order.OrderStatus != InpatientOrderStatusEnum.Maintained)
                throw new InvalidOperationException(
                    $"Opname Request '{order.InpatientOrderId}' harus Requested untuk diproses (status: {order.OrderStatus}).");

            EnsurePatientAvailable(order.Pasien);
            var prosedur = ResolveProsedurMasukInap(request.Registration);
            var admission = CreateAdmission(order.Pasien, request.KelasDkId, request.BangsalId,
                opnameRequestId: null, reservationId: null, request.UserId, occurredAt, inpatientOrderId: order.InpatientOrderId);
            var reg = CreateRegistration(admission, request.Registration);
            var regInap = CreateRegInap(admission, reg, prosedur);
            var fulfilled = order.Fulfill(admission.RegId, request.UserId, occurredAt);
            var snapshot = AuditLogSnapshotJson.Serialize(order);

            using (var trans = TransHelper.NewScope())
            {
                SaveCommon(admission, reg, regInap);
                _inpatientOrderRepo!.SaveChanges(fulfilled);
                SaveSourceAudit(fulfilled.AuditTrail.Modified, nameof(InpatientOrderModel),
                    fulfilled.InpatientOrderId, snapshot);
                trans.Complete();
            }

            RecordTrackerRegistrationGracefully(order, admission.RegId, occurredAt);

            await RealizeEmrOpnameRequestGracefully(order, admission.RegId, cancellationToken);

            await _publisher.PublishRanapCreatedAsync(admission.RegId, cancellationToken);

            var waitingListId = await PlaceWaitingListGracefully(
                admission, request.KelasId, request.BangsalId, request.KelasDkId,
                request.Priority, request.UserId, occurredAt, order.KelasRawat);

            return ToResponse(admission, waitingListId);
        }

        var opname = _opnameRequestRepo.LoadEntity(request)
            .GetValueOrThrow($"Opname Request '{request.OpnameRequestId}' tidak ditemukan.");
        if (opname.OpnameRequestStatus != OpnameRequestStatusEnum.Requested)
            throw new InvalidOperationException(
                $"Opname Request '{opname.OpnameRequestId}' harus Requested untuk diproses (status: {opname.OpnameRequestStatus}).");

        EnsurePatientAvailable(opname.Pasien);
        var legacyProsedur = ResolveProsedurMasukInap(request.Registration);
        var legacyAdmission = CreateAdmission(opname.Pasien, request.KelasDkId, request.BangsalId,
            opname.OpnameRequestId, null, request.UserId, occurredAt, inpatientOrderId: opname.OpnameRequestId);
        var legacyReg = CreateRegistration(legacyAdmission, request.Registration);
        var legacyRegInap = CreateRegInap(legacyAdmission, legacyReg, legacyProsedur);
        var legacyFulfilled = opname.Fulfill(legacyAdmission.RegId, request.UserId, occurredAt);
        var legacySnapshot = AuditLogSnapshotJson.Serialize(opname);

        using (var trans = TransHelper.NewScope())
        {
            SaveCommon(legacyAdmission, legacyReg, legacyRegInap);
            _opnameRequestRepo.SaveChanges(legacyFulfilled);
            SaveSourceAudit(legacyFulfilled.AuditTrail.Modified, nameof(OpnameRequestModel),
                legacyFulfilled.OpnameRequestId, legacySnapshot);
            trans.Complete();
        }

        RecordTrackerRegistrationGracefully(opname, legacyAdmission.RegId, occurredAt);

        await _publisher.PublishRanapCreatedAsync(legacyAdmission.RegId, cancellationToken);

        var legacyWaitingListId = await PlaceWaitingListGracefully(
            legacyAdmission, request.KelasId, request.BangsalId, request.KelasDkId,
            request.Priority, request.UserId, occurredAt);

        return ToResponse(legacyAdmission, legacyWaitingListId);
    }

    public async Task<AdmProcessAdmissionResponse> ProcessReservation(
        AdmProcessReservationCmd request, CancellationToken cancellationToken)
    {
        ValidateRequest(request.ReservationId, request.KelasDkId, request.BangsalId,
            request.UserId, request.Registration, request.IsBbl);
        var occurredAt = _tglJamProvider.Now;

        var orderMaybe = _inpatientOrderRepo?.LoadEntity(InpatientOrderModel.Key(request.ReservationId))
            ?? MayBe<InpatientOrderModel>.None;

        if (orderMaybe.HasValue)
        {
            var order = orderMaybe.Value;
            EnsurePatientAvailable(order.Pasien);
            var prosedur = ResolveProsedurMasukInap(request.Registration);
            var bangsal = _wardGateway.ResolveBangsalForCareClass(request.BangsalId, request.KelasDkId);
            if (order.OrderStatus == InpatientOrderStatusEnum.Requested)
            {
                var kelasRawat = ResolveKelasRawat(request.KelasId, request.BangsalId, request.KelasDkId, order.KelasRawat);
                order = order.Maintain(order.PlannedDate, kelasRawat, bangsal, request.UserId, occurredAt);
            }

            if (order.OrderStatus != InpatientOrderStatusEnum.Maintained)
                throw new InvalidOperationException(
                    $"Reservation '{order.InpatientOrderId}' harus Maintained untuk direalisasi (status: {order.OrderStatus}).");

            var admission = CreateAdmission(order.Pasien, request.KelasDkId, request.BangsalId,
                opnameRequestId: null, reservationId: null, request.UserId, occurredAt, bangsal, inpatientOrderId: order.InpatientOrderId);
            var reg = CreateRegistration(admission, request.Registration);
            var regInap = CreateRegInap(admission, reg, prosedur);
            var fulfilled = order.Fulfill(admission.RegId, request.UserId, occurredAt);
            var snapshot = AuditLogSnapshotJson.Serialize(order);

            using (var trans = TransHelper.NewScope())
            {
                SaveCommon(admission, reg, regInap);
                _inpatientOrderRepo!.SaveChanges(fulfilled);
                SaveSourceAudit(fulfilled.AuditTrail.Modified, nameof(InpatientOrderModel),
                    fulfilled.InpatientOrderId, snapshot);
                trans.Complete();
            }

            RecordTrackerRegistrationGracefully(order, admission.RegId, occurredAt);

            await RealizeEmrOpnameRequestGracefully(order, admission.RegId, cancellationToken);

            await _publisher.PublishRanapCreatedAsync(admission.RegId, cancellationToken);

            var waitingListId = await PlaceWaitingListGracefully(
                admission, request.KelasId, request.BangsalId, request.KelasDkId,
                request.Priority, request.UserId, occurredAt, order.KelasRawat);

            return ToResponse(admission, waitingListId);
        }

        var reservation = _reservationRepo.LoadEntity(request)
            .GetValueOrThrow($"Reservation '{request.ReservationId}' tidak ditemukan.");

        EnsurePatientAvailable(reservation.Pasien);
        var legacyProsedur = ResolveProsedurMasukInap(request.Registration);
        var legacyBangsal = _wardGateway.ResolveBangsalForCareClass(request.BangsalId, request.KelasDkId);
        if (reservation.ReservationStatus == ReservationStatusEnum.Reserved)
            reservation = reservation.Maintain(
                reservation.PlannedDate, reservation.KelasRawat, legacyBangsal, request.UserId, occurredAt);

        if (reservation.ReservationStatus != ReservationStatusEnum.Maintained)
            throw new InvalidOperationException(
                $"Reservation '{reservation.ReservationId}' harus Maintained untuk direalisasi (status: {reservation.ReservationStatus}).");

        var legacyAdmission = CreateAdmission(reservation.Pasien, request.KelasDkId, request.BangsalId,
            null, reservation.ReservationId, request.UserId, occurredAt, legacyBangsal, inpatientOrderId: reservation.ReservationId);
        var legacyReg = CreateRegistration(legacyAdmission, request.Registration);
        var legacyRegInap = CreateRegInap(legacyAdmission, legacyReg, legacyProsedur);
        var realized = reservation.Realize(legacyAdmission.RegId, request.UserId, occurredAt);
        var legacySnapshot = AuditLogSnapshotJson.Serialize(reservation);

        using (var trans = TransHelper.NewScope())
        {
            SaveCommon(legacyAdmission, legacyReg, legacyRegInap);
            _reservationRepo.SaveChanges(realized);
            SaveSourceAudit(realized.AuditTrail.Modified, nameof(ReservationModel),
                realized.ReservationId, legacySnapshot);
            trans.Complete();
        }

        RecordTrackerRegistrationGracefully(reservation, legacyAdmission.RegId, occurredAt);

        await _publisher.PublishRanapCreatedAsync(legacyAdmission.RegId, cancellationToken);

        var legacyWaitingListId = await PlaceWaitingListGracefully(
            legacyAdmission, request.KelasId, request.BangsalId, request.KelasDkId,
            request.Priority, request.UserId, occurredAt, reservation.KelasRawat);

        return ToResponse(legacyAdmission, legacyWaitingListId);
    }

    public async Task<AdmProcessAdmissionResponse> ProcessDirectAdmission(
        AdmProcessDirectAdmissionCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        ValidateRequest(request.PasienId, request.KelasDkId, request.BangsalId,
            request.UserId, request.Registration);
        var occurredAt = _tglJamProvider.Now;
        var pasien = _pasienRepo.LoadEntity(PasienModel.Key(request.PasienId))
            .GetValueOrThrow($"Pasien '{request.PasienId}' tidak ditemukan.");

        EnsurePatientAvailable(pasien.ToReff());
        var prosedur = ResolveProsedurMasukInap(request.Registration);
        var admission = CreateAdmission(pasien.ToReff(), request.KelasDkId, request.BangsalId,
            null, null, request.UserId, occurredAt);
        var reg = CreateRegistration(admission, request.Registration);
        var regInap = CreateRegInap(admission, reg, prosedur);

        using (var trans = TransHelper.NewScope())
        {
            SaveCommon(admission, reg, regInap);
            trans.Complete();
        }

        await _publisher.PublishRanapCreatedAsync(admission.RegId, cancellationToken);

        var waitingListId = await PlaceWaitingListGracefully(
            admission, request.KelasId, request.BangsalId, request.KelasDkId,
            request.Priority, request.UserId, occurredAt);

        return ToResponse(admission, waitingListId);
    }

    public async Task<AdmProcessAdmissionResponse> ProcessInpatientOrder(
        AdmProcessInpatientOrderCmd request, CancellationToken cancellationToken)
    {
        ValidateRequest(request.InpatientOrderId, request.KelasDkId, request.BangsalId,
            request.UserId, request.Registration);
        var occurredAt = _tglJamProvider.Now;
        if (_inpatientOrderRepo == null)
            throw new InvalidOperationException("IInpatientOrderRepo is not configured.");

        var order = _inpatientOrderRepo.LoadEntity(request)
            .GetValueOrThrow($"Inpatient Order '{request.InpatientOrderId}' tidak ditemukan.");

        EnsurePatientAvailable(order.Pasien);
        var prosedur = ResolveProsedurMasukInap(request.Registration);
        var bangsal = _wardGateway.ResolveBangsalForCareClass(request.BangsalId, request.KelasDkId);

        if (order.OrderSource == OrderSourceEnum.AdmisiBooking && order.OrderStatus == InpatientOrderStatusEnum.Requested)
        {
            var kelasRawat = ResolveKelasRawat(request.KelasId, request.BangsalId, request.KelasDkId, order.KelasRawat);
            order = order.Maintain(order.PlannedDate, kelasRawat, bangsal, request.UserId, occurredAt);
        }

        if (order.OrderStatus is not InpatientOrderStatusEnum.Requested and not InpatientOrderStatusEnum.Maintained)
            throw new InvalidOperationException(
                $"Inpatient Order '{order.InpatientOrderId}' harus Requested atau Maintained untuk diproses (status: {order.OrderStatus}).");

        var admission = CreateAdmission(order.Pasien, request.KelasDkId, request.BangsalId,
            opnameRequestId: null, reservationId: null, request.UserId, occurredAt, bangsal, inpatientOrderId: order.InpatientOrderId);
        var reg = CreateRegistration(admission, request.Registration);
        var regInap = CreateRegInap(admission, reg, prosedur);
        var fulfilled = order.Fulfill(admission.RegId, request.UserId, occurredAt);
        var snapshot = AuditLogSnapshotJson.Serialize(order);

        using (var trans = TransHelper.NewScope())
        {
            SaveCommon(admission, reg, regInap);
            _inpatientOrderRepo.SaveChanges(fulfilled);
            SaveSourceAudit(fulfilled.AuditTrail.Modified, nameof(InpatientOrderModel),
                fulfilled.InpatientOrderId, snapshot);
            trans.Complete();
        }

        RecordTrackerRegistrationGracefully(order, admission.RegId, occurredAt);

        await RealizeEmrOpnameRequestGracefully(order, admission.RegId, cancellationToken);

        await _publisher.PublishRanapCreatedAsync(admission.RegId, cancellationToken);

        var waitingListId = await PlaceWaitingListGracefully(
            admission, request.KelasId, request.BangsalId, request.KelasDkId,
            request.Priority, request.UserId, occurredAt, order.KelasRawat);

        return ToResponse(admission, waitingListId);
    }

    private async Task<string?> PlaceWaitingListGracefully(
        AdmissionModel admission,
        string? kelasId,
        string bangsalId,
        string kelasDkId,
        int priority,
        string userId,
        DateTime occurredAt,
        KelasReff? fallbackKelas = null)
    {
        try
        {
            var kelasRawat = ResolveKelasRawat(kelasId, bangsalId, kelasDkId, fallbackKelas);
            var bangsal = admission.Bangsal ?? _wardGateway.ResolveBangsal(bangsalId);

            var waitingList = WaitingListModel.Create(
                admission.RegId,
                admission.Pasien,
                kelasRawat,
                bangsal,
                priority,
                userId,
                occurredAt);

            _waitingListRepo.SaveChanges(waitingList);

            _auditRepo.SaveChanges(AuditLog.Create(
                waitingList.AuditTrail.Created,
                "CREATE",
                nameof(WaitingListModel),
                waitingList.WaitingListId));

            _wardGateway.NotifyHandOver(new WardAccommodationHandOver(
                waitingList.WaitingListId,
                waitingList.RegId,
                waitingList.Bangsal.BangsalId,
                waitingList.KelasRawat.KelasId,
                waitingList.WaitingListStatus));

            await _wardCockpitEventPublisher.PublishWaitingListUpdatedAsync(bangsalId);

            return waitingList.WaitingListId;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Registrasi ranap {RegId} berhasil dibuat, namun otomasi waiting list mengalami kendala: {ErrorMessage}",
                admission.RegId, ex.Message);
            return null;
        }
    }

    private async Task RealizeEmrOpnameRequestGracefully(
        InpatientOrderModel order,
        string regId,
        CancellationToken cancellationToken)
    {
        if (_emrOpnameGateway is null)
            return;

        if (!order.ExternalSystemSource.StartsWith("EMR_", StringComparison.OrdinalIgnoreCase))
            return;

        if (string.IsNullOrWhiteSpace(order.ExternalReferenceId) || order.ExternalReferenceId == "-")
            return;

        try
        {
            await _emrOpnameGateway.RealizeAsync(order.ExternalReferenceId, regId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Registrasi ranap {RegId} berhasil dibuat, namun realisasi Opname Request EMR ({ExternalSystemSource}, {ExternalReferenceId}) mengalami kendala: {ErrorMessage}",
                regId, order.ExternalSystemSource, order.ExternalReferenceId, ex.Message);
        }
    }

    private void RecordTrackerRegistrationGracefully(
        OpnameRequestModel opname,
        string regId,
        DateTime occurredAt)
    {
        try
        {
            _trackerCoordinator.RecordAdmissionRegistered(opname, regId, occurredAt);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Registrasi ranap {RegId} berhasil dibuat, namun pencatatan tracker pasien dari OpnameRequest {OpnameRequestId} mengalami kendala: {ErrorMessage}",
                regId, opname.OpnameRequestId, ex.Message);
        }
    }

    private void RecordTrackerRegistrationGracefully(
        ReservationModel reservation,
        string regId,
        DateTime occurredAt)
    {
        try
        {
            _trackerCoordinator.RecordAdmissionRegistered(reservation, regId, occurredAt);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Registrasi ranap {RegId} berhasil dibuat, namun pencatatan tracker pasien dari Reservation {ReservationId} mengalami kendala: {ErrorMessage}",
                regId, reservation.ReservationId, ex.Message);
        }
    }

    private void RecordTrackerRegistrationGracefully(
        InpatientOrderModel order,
        string regId,
        DateTime occurredAt)
    {
        try
        {
            _trackerCoordinator.RecordAdmissionRegistered(order, regId, occurredAt);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Registrasi ranap {RegId} berhasil dibuat, namun pencatatan tracker pasien dari InpatientOrder {InpatientOrderId} mengalami kendala: {ErrorMessage}",
                regId, order.InpatientOrderId, ex.Message);
        }
    }

    private KelasReff ResolveKelasRawat(
        string? kelasId,
        string bangsalId,
        string kelasDkId,
        KelasReff? fallbackKelas = null)
    {
        if (!string.IsNullOrWhiteSpace(kelasId))
            return _wardGateway.ResolveKelas(kelasId);
        if (fallbackKelas is not null && !string.IsNullOrWhiteSpace(fallbackKelas.KelasId))
            return fallbackKelas;
        return _wardGateway.ResolveKelasForCareClass(bangsalId, kelasDkId);
    }

    private AdmissionModel CreateAdmission(PasienReff pasien, string kelasDkId, string bangsalId,
        string? opnameRequestId, string? reservationId, string userId, DateTime occurredAt,
        BangsalReff? resolvedBangsal = null, string inpatientOrderId = "-")
    {
        var kelasDk = _wardGateway.ResolveKelasDk(kelasDkId);
        var bangsal = resolvedBangsal ?? _wardGateway.ResolveBangsalForCareClass(bangsalId, kelasDkId);
        return AdmissionModel.Admit(pasien, kelasDk, bangsal, opnameRequestId, reservationId, userId, occurredAt, inpatientOrderId);
    }

    private RegModel CreateRegistration(AdmissionModel admission, AdmissionRegistrationData data)
    {
        var pasien = _pasienRepo.LoadEntity(PasienModel.Key(admission.Pasien.PasienId))
            .GetValueOrThrow($"Pasien '{admission.Pasien.PasienId}' tidak ditemukan.");
        var tipeJaminan = _tipeJaminanRepo.LoadEntity(data)
            .GetValueOrThrow($"Tipe Jaminan '{data.TipeJaminanId}' tidak ditemukan.");
        var caraMasuk = _caraMasukRepo.LoadEntity(data)
            .GetValueOrThrow($"Cara Masuk '{data.CaraMasukDkId}' tidak ditemukan.");
        var rujukan = ResolveRujukan(caraMasuk, data.RujukanId);
        var dokter = _ppaRepo.LoadEntity(PpaType.Key(data.DokterId))
            .GetValueOrThrow($"Dokter '{data.DokterId}' tidak ditemukan.");
        var layanan = ResolveLayananFromBangsal(admission.Bangsal.BangsalId);
        var polis = ResolvePolis(pasien, tipeJaminan);

        var (jenisInap, regIbu) = ResolveJenisInapAndRegIbu(pasien, admission, data);

        return _regFactory.CreateRegInapFromAdmission(admission, pasien, tipeJaminan, polis,
            caraMasuk, rujukan, dokter, layanan, data.PesertaJaminanId, jenisInap, regIbu);
    }

    private (JenisInapType JenisInap, string RegIbu) ResolveJenisInapAndRegIbu(
        PasienModel pasien,
        AdmissionModel admission,
        AdmissionRegistrationData data)
    {
        var regDate = DateOnly.FromDateTime(admission.AuditTrail.Created.Timestamp);
        var jenisInapId = InpatientAgePolicy.ResolveJenisInap(
            pasien.Person.TglLahir, regDate, data.JenisInapId);

        if (jenisInapId == InpatientAgePolicy.JENIS_INAP_PERINATAL)
        {
            var regIbuId = data.RegIbuId;
            if (string.IsNullOrWhiteSpace(regIbuId))
            {
                var mrIbu = pasien.MrIbu;
                if (!string.IsNullOrWhiteSpace(mrIbu))
                {
                    var regsIbu = _regAktifRepo?.ListData(PasienModel.Key(mrIbu)) ?? [];
                    var activeMotherReg = regsIbu
                        .Where(r => r.JenisReg == JenisRegEnum.RegInap)
                        .OrderByDescending(r => r.RegDate)
                        .FirstOrDefault(r => IsObstetriInpatientReg(r.RegId));

                    if (activeMotherReg is not null)
                    {
                        regIbuId = activeMotherReg.RegId;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(regIbuId))
                return (JenisInapType.Perinatal, string.Empty);

            var activeMotherOpt = _regAktifRepo.LoadEntity(RegModel.Key(regIbuId));
            if (!activeMotherOpt.HasValue)
                throw new InvalidOperationException($"Register Ibu '{regIbuId}' tidak aktif di rawat inap.");

            var activeMother = activeMotherOpt.Value;
            if (activeMother.JenisReg != JenisRegEnum.RegInap)
                throw new InvalidOperationException($"Register Ibu '{regIbuId}' bukan registrasi rawat inap.");

            var motherRegOpt = _regRepo.LoadEntity(RegModel.Key(regIbuId));
            if (!motherRegOpt.HasValue)
                throw new InvalidOperationException($"Registrasi ibu '{regIbuId}' tidak ditemukan.");

            if (motherRegOpt.Value.JenisInap?.JenisInapId != InpatientAgePolicy.JENIS_INAP_OBSTETRI)
                throw new InvalidOperationException("JENIS INAP IBU invalid: Registrasi ibu harus berjenis inap Obstetri.");

            return (JenisInapType.Perinatal, regIbuId);
        }

        var jenisInap = JenisInapType.FromId(jenisInapId);
        return (jenisInap, string.Empty);
    }

    private bool IsObstetriInpatientReg(string regId)
    {
        var regOpt = _regRepo.LoadEntity(RegModel.Key(regId));
        return regOpt.HasValue &&
               regOpt.Value.JenisInap?.JenisInapId == InpatientAgePolicy.JENIS_INAP_OBSTETRI;
    }

    private LayananType ResolveLayananFromBangsal(string bangsalId)
    {
        var bangsal = _bangsalRepo.LoadEntity(BangsalType.Key(bangsalId))
            .GetValueOrThrow($"Bangsal '{bangsalId}' tidak ditemukan.");

        var mappedLayananId = bangsal.Layanan.LayananId;
        if (string.IsNullOrWhiteSpace(mappedLayananId) || mappedLayananId == "-")
            throw new InvalidOperationException(
                $"Bangsal '{bangsalId}' tidak memiliki mapping Layanan Rawat Inap.");

        var layanan = _layananRepo.LoadEntity(LayananType.Key(mappedLayananId))
            .GetValueOrThrow(
                $"Layanan '{mappedLayananId}' untuk Bangsal '{bangsalId}' tidak ditemukan.");

        if (layanan.InstalasiDk.InstalasiDkId != InstalasiDkType.RawatInap.InstalasiDkId)
            throw new InvalidOperationException(
                $"Layanan '{layanan.LayananId}' untuk Bangsal '{bangsalId}' bukan instalasi rawat inap.");

        return layanan;
    }

    private RujukanType ResolveRujukan(CaraMasukDkType caraMasuk, string? rujukanId)
    {
        if (!caraMasuk.RequiresRujukan)
            return RujukanType.Default;

        Guard.Against.NullOrWhiteSpace(rujukanId, nameof(AdmissionRegistrationData.RujukanId));
        return _rujukanRepo.LoadEntity(RujukanType.Key(rujukanId))
            .GetValueOrThrow($"Rujukan '{rujukanId}' tidak ditemukan.");
    }

    private static RegInapModel CreateRegInap(
        AdmissionModel admission,
        RegModel reg,
        ProsedurMasukInapType prosedur)
        => RegInapModel.Create(
            reg.RegId,
            prosedur,
            reg.Dokter,
            DateOnly.FromDateTime(admission.AuditTrail.Created.Timestamp));

    private PolisModel ResolvePolis(PasienModel pasien, TipeJaminanType tipeJaminan)
    {
        if (tipeJaminan.CaraBayarDk.CaraBayarDkId == BAYAR_SENDIRI)
            return PolisModel.Default;

        var polisView = _polisRepo.ListData(pasien)
            .FirstOrDefault(x => x.TipeJaminan == tipeJaminan.ToReff())
            ?? throw new ArgumentException("Polis not found");
        return _polisRepo.LoadEntity(polisView).GetValueOrThrow("Polis not found");
    }

    private ProsedurMasukInapType ResolveProsedurMasukInap(AdmissionRegistrationData data)
        => _prosedurMasukInapRepo.LoadEntity(data)
            .GetValueOrThrow(
                $"Prosedur Masuk Inap '{data.ProsedurMasukInapId}' tidak ditemukan.");

    private void EnsurePatientAvailable(PasienReff pasien)
    {
        var activeAdmission = _admissionRepo
            .ListData(new AdmissionListFilter(PasienId: pasien.PasienId))
            .FirstOrDefault(x => x.AdmissionStatus is not AdmissionStatusEnum.Completed
                and not AdmissionStatusEnum.Cancelled);
        if (activeAdmission is not null)
            throw new InvalidOperationException(
                $"Pasien '{pasien.PasienId}' masih memiliki admission aktif ({activeAdmission.RegId}).");

        if (_regAktifRepo.IsPasienAktif(PasienModel.Key(pasien.PasienId), JenisRegEnum.RegInap))
            throw new InvalidOperationException(
                $"Pasien '{pasien.PasienId}' masih memiliki registrasi rawat inap aktif.");
    }

    private void SaveCommon(AdmissionModel admission, RegModel reg, RegInapModel regInap)
    {
        _admissionRepo.SaveChanges(admission);
        _regRepo.SaveChanges(reg);
        _regInapRepo.SaveChanges(regInap);
        _regAktifRepo.SaveChanges(RegAktifModel.CreateFromReg(reg));
        _auditRepo.SaveChanges(AuditLog.Create(
            admission.AuditTrail.Created, "CREATE", nameof(AdmissionModel), admission.RegId));
    }

    private void SaveSourceAudit(AuditInfoType audit, string entityName, string entityId, string snapshot)
        => _auditRepo.SaveChanges(AuditLog.Create(
            audit, "UPDATE", entityName, entityId, originalDataJson: snapshot));

    private static AdmProcessAdmissionResponse ToResponse(AdmissionModel admission, string? waitingListId = null)
        => new(admission.RegId, admission.AdmissionStatus, waitingListId);

    private static void ValidateRequest(string sourceId, string kelasDkId, string bangsalId,
        string userId, AdmissionRegistrationData data, bool isBbl = false)
    {
        Guard.Against.NullOrWhiteSpace(sourceId);
        Guard.Against.NullOrWhiteSpace(kelasDkId);
        Guard.Against.NullOrWhiteSpace(bangsalId);
        Guard.Against.NullOrWhiteSpace(userId);
        Guard.Against.Null(data);
        Guard.Against.NullOrWhiteSpace(data.TipeJaminanId);
        Guard.Against.NullOrWhiteSpace(data.CaraMasukDkId);
        Guard.Against.NullOrWhiteSpace(data.ProsedurMasukInapId);
        Guard.Against.NullOrWhiteSpace(data.DokterId);
        Guard.Against.Null(data.PesertaJaminanId);

        var isBblFlow = isBbl || data.IsBbl;
        if (isBblFlow && string.IsNullOrWhiteSpace(data.EffectiveRegIbuId))
        {
            throw new ValidationException("Pasien BBL wajib menyertakan Register Ibu yang valid.");
        }
    }
}
