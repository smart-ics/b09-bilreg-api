using System.Transactions;
using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BedUsageContext.BedOperationalFeature;
using Bilreg.Application.BedUsageContext.BhpRanapFeature;
using Bilreg.Application.BedUsageContext.Integration;
using Bilreg.Application.BedUsageContext.WaitingListFeature;
using Bilreg.Application.BedUsageContext.WardCockpitFeature;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.ChargeContext.RoomChargeFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.BedOperationalFeature;
using Bilreg.Domain.BedUsageContext.PakaiBedFeature;
using Bilreg.Domain.BedUsageContext.WaitingListFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.RoomChargeFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.BedUsageContext.PakaiBedFeature.UseCases
{
    public record PakaiBedVoidCommand(
        string PakaiBedId, string UserId, string VoidReason, string UserAgent, string RemoteIpAddress, string? CancelScope = null, bool ReturnToPreviousBed = false)
        : IRequest, IPakaiBed;

    public class PreviousBedUnavailableException : Exception
    {
        public string Code { get; }
        public string BedId { get; }
        public string BedStatus { get; }

        public PreviousBedUnavailableException(string code, string bedId, string bedStatus, string message)
            : base(message)
        {
            Code = code;
            BedId = bedId;
            BedStatus = bedStatus;
        }
    }

    public class PakaiBedDeleteCommandHandler : IRequestHandler<PakaiBedVoidCommand>
    {
        private static readonly DateTime EmptyKeluarDate = new(3000, 1, 1);
        private readonly IPakaiBedRepo _pakaiBedRepo;
        private readonly IAuditRepo _auditRepo;
        private readonly ITglJamProvider _tglJamProvider;
        private readonly IPakaiBedBillingLockChecker? _billingLockChecker;
        private readonly IPakaiBedDal? _pakaiBedDal;
        private readonly ITindakanRepo? _tindakanRepo;
        private readonly IWaitingListRepo? _waitingListRepo;
        private readonly IRegRepo? _regRepo;
        private readonly IBedRepo? _bedRepo;
        private readonly IBangsalRepo? _bangsalRepo;
        private readonly IBedOperationalRepo? _bedOperationalRepo;
        private readonly IWardCockpitEventPublisher? _eventPublisher;
        private readonly IEmr20AntrianRanapGateway? _emr20Gateway;
        private readonly IBhpRanapRepo? _bhpRanapRepo;
        private readonly IRoomChargeRepo? _roomChargeRepo;
        private readonly ITrsBillingRepo? _trsBillingRepo;
        private readonly ITataRekeningRepo? _tataRekeningRepo;
        private readonly ISqlConnectionScope? _connectionScope;

        public PakaiBedDeleteCommandHandler(
            IPakaiBedRepo pakaiBedRepo, 
            IAuditRepo auditRepo, 
            ITglJamProvider tglJamProvider,
            IPakaiBedBillingLockChecker? billingLockChecker = null,
            IPakaiBedDal? pakaiBedDal = null,
            ITindakanRepo? tindakanRepo = null,
            IWaitingListRepo? waitingListRepo = null,
            IRegRepo? regRepo = null,
            IBedRepo? bedRepo = null,
            IBangsalRepo? bangsalRepo = null,
            IBedOperationalRepo? bedOperationalRepo = null,
            IWardCockpitEventPublisher? eventPublisher = null,
            IEmr20AntrianRanapGateway? emr20Gateway = null,
            IBhpRanapRepo? bhpRanapRepo = null,
            IRoomChargeRepo? roomChargeRepo = null,
            ITrsBillingRepo? trsBillingRepo = null,
            ITataRekeningRepo? tataRekeningRepo = null,
            ISqlConnectionScope? connectionScope = null)
        {
            _pakaiBedRepo = pakaiBedRepo;
            _auditRepo = auditRepo;
            _tglJamProvider = tglJamProvider;
            _billingLockChecker = billingLockChecker;
            _pakaiBedDal = pakaiBedDal;
            _tindakanRepo = tindakanRepo;
            _waitingListRepo = waitingListRepo;
            _regRepo = regRepo;
            _bedRepo = bedRepo;
            _bangsalRepo = bangsalRepo;
            _bedOperationalRepo = bedOperationalRepo;
            _eventPublisher = eventPublisher;
            _emr20Gateway = emr20Gateway;
            _bhpRanapRepo = bhpRanapRepo;
            _roomChargeRepo = roomChargeRepo;
            _trsBillingRepo = trsBillingRepo;
            _tataRekeningRepo = tataRekeningRepo;
            _connectionScope = connectionScope;
        }

        public async Task Handle(PakaiBedVoidCommand request, CancellationToken cancellationToken)
        {
            Guard.Against.NullOrWhiteSpace(request.PakaiBedId);
            Guard.Against.NullOrWhiteSpace(request.UserId);
            Guard.Against.NullOrWhiteSpace(request.VoidReason);

            var saved = _pakaiBedRepo.LoadEntity(PakaiBedModel.Key(request.PakaiBedId))
                .GetValueOrThrow($"Trs. Pakai Bed {request.PakaiBedId} not found");

            // Check if cancellation scope is for baby only
            if (string.Equals(request.CancelScope, "bayi", StringComparison.OrdinalIgnoreCase))
            {
                await HandleCancelBabyScopeAsync(saved, request, cancellationToken);
                return;
            }

            // 1. Billing Lock Check
            if (_billingLockChecker != null)
            {
                if (_billingLockChecker.CheckIsBillingLocked(saved.Reg.RegId))
                {
                    throw new BillingLockedException(saved.Reg.RegId);
                }
            }

            // 2. Active Tindakan / BHP Guard (cross-date + historical fallback, preserving cross-ward isolation)
            var targetPakaiBedIds = string.IsNullOrWhiteSpace(saved.PakaiBedId)
                ? Array.Empty<string>()
                : new[] { saved.PakaiBedId.Trim() };
            if (HasActiveTransactions(
                    saved.Reg.RegId,
                    targetPakaiBedIds,
                    saved.Layanan?.LayananId,
                    saved.Periode.Masuk.Timestamp))
            {
                throw new InvalidOperationException("Batal pemakaian bed tidak diizinkan karena pasien masih memiliki tindakan aktif.");
            }

            // 2a. Resolve rooming-in baby RegIds and validate no active baby tindakan/BHP before voiding
            var precheckBabyRegIds = await ResolveRoomingInBabyRegIdsAsync(request.PakaiBedId);
            foreach (var babyRegId in precheckBabyRegIds)
            {
                if (string.Equals(babyRegId, saved.Reg.RegId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var (babyPakaiBedIds, babyLayananId, babyTglJamIn) = await ResolveBabyScopeTargetAsync(saved, babyRegId);
                if (HasActiveTransactions(babyRegId, babyPakaiBedIds, babyLayananId, babyTglJamIn))
                {
                    throw new InvalidOperationException("Tindakan bayi harus dibatalkan/void terlebih dahulu sebelum membatalkan penempatan.");
                }
            }

            var snapshotJson = AuditLogSnapshotJson.Serialize(saved);
            var occurredAt = _tglJamProvider.Now;
            var affectedBangsalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Prime shared connection scope before transaction
            _connectionScope?.GetConnection();

            // Pre-fetch read-only data before opening TransactionScope
            var activeRoomCharges = GetActiveRoomChargesForPakaiBed(saved.Reg.RegId, request.PakaiBedId);
            var preloadedTataRekening = new Dictionary<string, TataRekeningModel?>(StringComparer.OrdinalIgnoreCase);
            if (_tataRekeningRepo != null && activeRoomCharges.Count > 0)
            {
                foreach (var rcRegId in activeRoomCharges.Select(x => x.RegId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    preloadedTataRekening[rcRegId] = _tataRekeningRepo.LoadEntity(RegModel.Key(rcRegId))
                        .Match<TataRekeningModel?>(
                            onSome: x => x,
                            onNone: () => null
                        );
                }
            }

            BangsalReff? targetBangsal = null;
            List<WaitingListModel> listWl = [];
            WaitingListModel? matchedWl = null;
            RegModel? preloadedReg = null;
            var babyRegIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var babyWlMap = new Dictionary<string, List<WaitingListModel>>(StringComparer.OrdinalIgnoreCase);
            var babyRegMap = new Dictionary<string, RegModel?>(StringComparer.OrdinalIgnoreCase);

            if (_waitingListRepo != null)
            {
                if (_bedRepo != null && _bangsalRepo != null && !string.IsNullOrWhiteSpace(saved.Bed?.BedId))
                {
                    var maybeBed = _bedRepo.LoadEntity(BedType.Key(saved.Bed.BedId));
                    if (maybeBed.HasValue && !string.IsNullOrWhiteSpace(maybeBed.Value.Bangsal?.BangsalId) && maybeBed.Value.Bangsal.BangsalId != "-")
                    {
                        var maybeBsl = _bangsalRepo.LoadEntity(BangsalType.Key(maybeBed.Value.Bangsal.BangsalId));
                        if (maybeBsl.HasValue)
                        {
                            targetBangsal = maybeBsl.Value.ToReff();
                        }
                    }
                }
                targetBangsal ??= new BangsalReff(saved.Layanan.LayananId, saved.Layanan.LayananName);

                listWl = _waitingListRepo.ListByRegId(saved.Reg.RegId)?.ToList() ?? [];
                matchedWl = listWl.FirstOrDefault(x => x.PlacedPakaiBedId == request.PakaiBedId)
                         ?? listWl.FirstOrDefault(x => x.WaitingListStatus == WaitingListStatusEnum.Placed);

                if (matchedWl == null
                    && !listWl.Any(x => x.WaitingListStatus == WaitingListStatusEnum.Waiting || x.WaitingListStatus == WaitingListStatusEnum.Reserved)
                    && _regRepo != null)
                {
                    var maybeReg = _regRepo.LoadEntity(RegModel.Key(saved.Reg.RegId));
                    if (maybeReg.HasValue && maybeReg.Value.IsAktif)
                    {
                        preloadedReg = maybeReg.Value;
                    }
                }

                if (_pakaiBedDal != null)
                {
                    var dalBabies = await _pakaiBedDal.GetRoomingInBabyRegIdsAsync(request.PakaiBedId);
                    if (dalBabies != null)
                    {
                        foreach (var bReg in dalBabies.Where(x => !string.IsNullOrWhiteSpace(x)))
                        {
                            babyRegIds.Add(bReg.Trim());
                        }
                    }
                }
                else if (_pakaiBedRepo != null)
                {
                    var repoBabies = await _pakaiBedRepo.GetRoomingInBabyRegIdsAsync(request.PakaiBedId);
                    if (repoBabies != null)
                    {
                        foreach (var bReg in repoBabies.Where(x => !string.IsNullOrWhiteSpace(x)))
                        {
                            babyRegIds.Add(bReg.Trim());
                        }
                    }
                }

                foreach (var babyRegId in babyRegIds)
                {
                    if (string.Equals(babyRegId, saved.Reg.RegId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var bWlList = _waitingListRepo.ListByRegId(babyRegId)?.ToList() ?? [];
                    babyWlMap[babyRegId] = bWlList;

                    var hasActiveOrPlaced = bWlList.Any(x =>
                        x.WaitingListStatus == WaitingListStatusEnum.Waiting ||
                        x.WaitingListStatus == WaitingListStatusEnum.Placed ||
                        x.WaitingListStatus == WaitingListStatusEnum.Reserved);

                    if (!hasActiveOrPlaced && _regRepo != null)
                    {
                        var maybeBabyReg = _regRepo.LoadEntity(RegModel.Key(babyRegId));
                        if (maybeBabyReg.HasValue && maybeBabyReg.Value.IsAktif)
                        {
                            babyRegMap[babyRegId] = maybeBabyReg.Value;
                        }
                    }
                }
            }

            BedOperationalModel? preloadedBedOperational = null;
            if (_bedOperationalRepo != null)
            {
                var maybeBedOp = _bedOperationalRepo.LoadEntity(BedOperationalModel.Key(saved.Bed.BedId));
                preloadedBedOperational = maybeBedOp.Match(
                    onSome: bo => bo,
                    onNone: () =>
                    {
                        var bangsalId = saved.Layanan?.LayananId ?? "DEFAULT";
                        var kamarId = "DEFAULT";
                        if (_bedRepo != null)
                        {
                            var maybeBed = _bedRepo.LoadEntity(BedType.Key(saved.Bed.BedId));
                            if (maybeBed.HasValue)
                            {
                                bangsalId = maybeBed.Value.Bangsal?.BangsalId ?? bangsalId;
                                kamarId = maybeBed.Value.Kamar?.KamarId ?? kamarId;
                            }
                        }
                        return BedOperationalModel.Create(
                            saved.Bed.BedId,
                            bangsalId,
                            kamarId,
                            OccupancyPolicyReff.Default);
                    });
            }

            var previousBed = FindPreviousBed(saved);
            var shouldRevertWaitingList = !request.ReturnToPreviousBed || previousBed == null;

            using (var trans = new TransactionScope(
                TransactionScopeOption.Required,
                new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
                TransactionScopeAsyncFlowOption.Enabled))
            {
                // 2b. Race-condition guard: verify previous bed is still Available inside transaction
                if (previousBed != null)
                {
                    EnsurePreviousBedAvailable(previousBed, saved.Reg.RegId);
                }

                // 3. Update Domain Model state and persist
                saved.Void(request.UserId, occurredAt);
                _pakaiBedRepo.SaveChanges(saved);

                // 3a. Void active room charges scoped strictly to the voided pakaiBedId
                VoidActiveRoomChargesForPakaiBed(activeRoomCharges, preloadedTataRekening, request.UserId, request.VoidReason, occurredAt);

                // 4. Atomic Void on Bed & Room Charge in DAL
                if (_pakaiBedDal != null)
                {
                    var dalTask = shouldRevertWaitingList
                        ? _pakaiBedDal.VoidBedAndRoomChargeAsync(request.PakaiBedId, request.UserId, request.VoidReason, occurredAt)
                        : _pakaiBedDal.VoidBedAndRoomChargeAsync(request.PakaiBedId, request.UserId, request.VoidReason, occurredAt, revertWaitingList: false);
                    var dalBangsals = dalTask != null ? await dalTask : null;
                    if (dalBangsals != null)
                    {
                        foreach (var b in dalBangsals.Where(x => !string.IsNullOrWhiteSpace(x)))
                        {
                            affectedBangsalIds.Add(b.Trim());
                        }
                    }
                }

                // 5. Kembalikan pasien ke Waiting List (hanya jika tidak kembali ke bed lama)
            if (_waitingListRepo != null && shouldRevertWaitingList)
            {
                // 5a. Direct patient reversal / fallback
                if (matchedWl != null)
                {
                    var revertedWl = matchedWl.RevertToWaiting(request.UserId, occurredAt);
                    _waitingListRepo.SaveChanges(revertedWl);
                    if (!string.IsNullOrWhiteSpace(revertedWl.Bangsal?.BangsalId))
                    {
                        affectedBangsalIds.Add(revertedWl.Bangsal.BangsalId.Trim());
                    }
                }
                else if (preloadedReg != null)
                {
                    var reg = preloadedReg;
                    var isBaby = saved.Tarif == 0
                        || !string.IsNullOrWhiteSpace(reg.RegIbu)
                        || reg.JenisInap?.JenisInapId == "3";

                    var note = isBaby
                        ? "Batal Check-in Rawat Gabung"
                        : $"Batal Check-in: {request.VoidReason}";

                    var wlKelas = reg.Kelas != null && !string.IsNullOrWhiteSpace(reg.Kelas.KelasId) && reg.Kelas.KelasId != "-"
                        ? reg.Kelas
                        : (saved.Kelas ?? new KelasReff("-", "-"));

                    var newWl = WaitingListModel.Create(
                        reg.RegId,
                        reg.Pasien,
                        wlKelas,
                        targetBangsal!,
                        ArrivalSourceTypeEnum.Adm,
                        saved.Layanan != null ? new LayananReff(saved.Layanan.LayananId, saved.Layanan.LayananName) : new LayananReff("-", "-"),
                        reg.Dokter != null ? new DokterReff(reg.Dokter.PpaId, reg.Dokter.PpaName) : new DokterReff("-", "-"),
                        ClinicalUrgencyEnum.Routine,
                        note,
                        priority: 0,
                        auditUserId: request.UserId,
                        createdAt: occurredAt);

                    _waitingListRepo.Save(newWl);
                    if (!string.IsNullOrWhiteSpace(newWl.Bangsal?.BangsalId))
                    {
                        affectedBangsalIds.Add(newWl.Bangsal.BangsalId.Trim());
                    }
                }

                // 5b. Rooming-in baby waiting list handling & fallback
                foreach (var babyRegId in babyRegIds)
                {
                    if (string.Equals(babyRegId, saved.Reg.RegId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var babyWlList = babyWlMap.GetValueOrDefault(babyRegId, []);
                    var activeBabyWl = babyWlList.FirstOrDefault(x => x.WaitingListStatus == WaitingListStatusEnum.Waiting);

                    if (activeBabyWl != null)
                    {
                        if (!string.IsNullOrWhiteSpace(activeBabyWl.Bangsal?.BangsalId))
                        {
                            affectedBangsalIds.Add(activeBabyWl.Bangsal.BangsalId.Trim());
                        }
                    }
                    else
                    {
                        var placedBabyWl = babyWlList.FirstOrDefault(x => x.WaitingListStatus == WaitingListStatusEnum.Placed);
                        if (placedBabyWl != null)
                        {
                            var revertedBabyWl = placedBabyWl.RevertToWaiting(request.UserId, occurredAt);
                            _waitingListRepo.SaveChanges(revertedBabyWl);
                            if (!string.IsNullOrWhiteSpace(revertedBabyWl.Bangsal?.BangsalId))
                            {
                                affectedBangsalIds.Add(revertedBabyWl.Bangsal.BangsalId.Trim());
                            }
                        }
                        else if (babyRegMap.TryGetValue(babyRegId, out var babyReg) && babyReg != null)
                        {
                            var babyKelas = babyReg.Kelas != null && babyReg.Kelas.KelasId != "-"
                                ? babyReg.Kelas
                                : (saved.Kelas != null && saved.Kelas.KelasId != "-" ? saved.Kelas : new KelasReff("-", "-"));
                            var babyDokter = babyReg.Dokter != null
                                ? new DokterReff(babyReg.Dokter.PpaId, babyReg.Dokter.PpaName)
                                : new DokterReff("-", "-");
                            var babyLayanan = saved.Layanan != null
                                ? new LayananReff(saved.Layanan.LayananId, saved.Layanan.LayananName)
                                : new LayananReff("-", "-");

                            var fallbackBabyWl = WaitingListModel.Create(
                                babyReg.RegId,
                                babyReg.Pasien,
                                babyKelas,
                                targetBangsal!,
                                ArrivalSourceTypeEnum.Adm,
                                babyLayanan,
                                babyDokter,
                                ClinicalUrgencyEnum.Routine,
                                "Batal Check-in Rawat Gabung",
                                priority: 0,
                                auditUserId: request.UserId,
                                createdAt: occurredAt);

                            _waitingListRepo.Save(fallbackBabyWl);
                            if (!string.IsNullOrWhiteSpace(fallbackBabyWl.Bangsal?.BangsalId))
                            {
                                affectedBangsalIds.Add(fallbackBabyWl.Bangsal.BangsalId.Trim());
                            }
                        }
                    }
                }
            }

            // 6. Transisi BedOperational ke status kotor / House Keeping (CleaningRequired)
            if (_bedOperationalRepo != null && preloadedBedOperational != null)
            {
                var occurredAtUtc = occurredAt.Kind == DateTimeKind.Utc
                    ? occurredAt
                    : (occurredAt.Kind == DateTimeKind.Local
                        ? occurredAt.ToUniversalTime()
                        : DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc));

                var businessNow = _tglJamProvider.Now;
                var nowUtc = businessNow.Kind == DateTimeKind.Utc
                    ? businessNow
                    : (businessNow.Kind == DateTimeKind.Local
                        ? businessNow.ToUniversalTime()
                        : DateTime.SpecifyKind(businessNow, DateTimeKind.Utc));
                if (nowUtc < occurredAtUtc)
                {
                    nowUtc = occurredAtUtc;
                }

                var bedOperational = preloadedBedOperational;

                var latestTxOccurredAtUtc = bedOperational.ListReadinessTransaction
                    .OrderBy(x => x.OccurredAt)
                    .LastOrDefault()?.OccurredAt ?? DateTime.MinValue;

                if (occurredAtUtc <= latestTxOccurredAtUtc)
                {
                    var nextOccurred = latestTxOccurredAtUtc.AddSeconds(1);
                    occurredAtUtc = nextOccurred.Kind == DateTimeKind.Utc
                        ? nextOccurred
                        : DateTime.SpecifyKind(nextOccurred, DateTimeKind.Utc);
                }
                if (nowUtc < occurredAtUtc)
                {
                    nowUtc = occurredAtUtc;
                }

                var pkbPart = request.PakaiBedId.Length > 10 ? request.PakaiBedId[..10] : request.PakaiBedId;
                var shortGuid = Guid.NewGuid().ToString("N")[..8];
                var factId = $"FACT-VOID-{pkbPart}-{shortGuid}";
                if (factId.Length > 50)
                {
                    factId = factId[..50];
                }
                var reqId = $"REQ-{shortGuid}";

                var reason = $"Pembersihan Pasca Batal Check-In: {request.VoidReason}";

                var bedOp = bedOperational.SetCleaningRequired(
                    reason,
                    request.UserId,
                    occurredAtUtc,
                    nowUtc,
                    sourceFactId: factId,
                    requestId: reqId);
                _bedOperationalRepo.SaveChanges(bedOp);
            }

                // 5c. Restore previous PakaiBed & rooming-in baby PakaiBed when returning to previous bed
                if (!shouldRevertWaitingList && previousBed != null)
                {
                    RestorePreviousBedAndBabies(previousBed, saved, precheckBabyRegIds, request.UserId, occurredAt);
                }

                // 8. Audit Log
                var audit = CreateAudit(saved, snapshotJson, request);
                _auditRepo.SaveChanges(audit);

                trans.Complete();
            }

            if (_emr20Gateway != null && shouldRevertWaitingList)
            {
                await _emr20Gateway.DischargeRegRanapAsync(saved.Reg.RegId, isGabung: false, cancellationToken);
            }

            // 7. Notifikasi SignalR ke Ward Cockpit
            if (_eventPublisher != null)
            {
                var bangsalId = ResolveBangsalId(saved.Bed?.BedId, saved.Layanan?.LayananId);

                var voidBedId = (saved.Bed?.BedId ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(bangsalId) && !string.IsNullOrWhiteSpace(voidBedId))
                {
                    await _eventPublisher.PublishBedStatusChangedAsync(bangsalId, voidBedId, "Cleaning", cancellationToken: cancellationToken);
                    await _eventPublisher.PublishWaitingListUpdatedAsync(bangsalId, cancellationToken);
                }

                foreach (var extraBangsalId in affectedBangsalIds)
                {
                    if (!string.IsNullOrWhiteSpace(extraBangsalId) &&
                        !string.Equals(extraBangsalId, bangsalId?.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        await _eventPublisher.PublishBedStatusChangedAsync(extraBangsalId, saved.Bed.BedId, "Cleaning", cancellationToken: cancellationToken);
                        await _eventPublisher.PublishWaitingListUpdatedAsync(extraBangsalId, cancellationToken);
                    }
                }

                if (!shouldRevertWaitingList && previousBed != null)
                {
                    var prevBedId = (previousBed.Bed?.BedId ?? string.Empty).Trim();
                    var prevBangsalId = ResolveBangsalId(prevBedId, previousBed.Layanan?.LayananId);
                    if (!string.IsNullOrWhiteSpace(prevBangsalId) && !string.IsNullOrWhiteSpace(prevBedId))
                    {
                        await _eventPublisher.PublishBedStatusChangedAsync(prevBangsalId, prevBedId, "Occupied", cancellationToken: cancellationToken);
                        if (!string.Equals(prevBangsalId.Trim(), bangsalId?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                            !affectedBangsalIds.Contains(prevBangsalId.Trim()))
                        {
                            await _eventPublisher.PublishWaitingListUpdatedAsync(prevBangsalId, cancellationToken);
                        }
                    }
                }
            }
        }

        private PakaiBedModel? FindPreviousBed(PakaiBedModel current)
        {
            var history = _pakaiBedRepo.ListData(RegModel.Key(current.Reg.RegId))?.ToList() ?? [];
            return history
                .Where(x =>
                    !string.Equals(x.PakaiBedId?.Trim(), current.PakaiBedId?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    !x.AuditTrail.IsVoided &&
                    x.Periode.Keluar.Timestamp != DateTime.MinValue &&
                    x.Periode.Keluar.Timestamp.Date < EmptyKeluarDate &&
                    x.Periode.Keluar.Timestamp <= current.Periode.Masuk.Timestamp)
                .OrderByDescending(x => x.Periode.Keluar.Timestamp)
                .ThenByDescending(x => x.Periode.Masuk.Timestamp)
                .FirstOrDefault();
        }

        private void EnsurePreviousBedAvailable(PakaiBedModel previousBed, string currentRegId)
        {
            var prevBedId = (previousBed.Bed?.BedId ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(prevBedId))
                return;

            var prevBedCode = string.IsNullOrWhiteSpace(previousBed.Bed?.BedName) ? prevBedId : previousBed.Bed.BedName;
            var prevBangsalName = previousBed.Layanan?.LayananName ?? string.Empty;

            var maybeOccupant = _pakaiBedRepo.GetActiveOccupant(BedType.Key(prevBedId));
            if (maybeOccupant.HasValue &&
                !string.Equals(maybeOccupant.Value.Reg.RegId?.Trim(), currentRegId?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                var occupant = maybeOccupant.Value;
                throw new PreviousBedUnavailableException(
                    "PREVIOUS_BED_OCCUPIED",
                    prevBedId,
                    "Occupied",
                    $"Bed {prevBedCode} ({prevBangsalName}) sedang terisi oleh pasien {occupant.Reg.PasienName} ({occupant.Reg.RegId}).");
            }

            if (_bedOperationalRepo != null)
            {
                var maybeBedOp = _bedOperationalRepo.LoadEntity(BedOperationalModel.Key(prevBedId));
                if (maybeBedOp.HasValue)
                {
                    var op = maybeBedOp.Value;
                    if (op.CurrentReadiness is BedReadinessStatusEnum.CleaningRequired or BedReadinessStatusEnum.CleaningInProgress ||
                        op.CurrentBlockerState.RestrictionType == BedRestrictionTypeEnum.Cleaning)
                    {
                        throw new PreviousBedUnavailableException(
                            "PREVIOUS_BED_UNAVAILABLE",
                            prevBedId,
                            "Cleaning",
                            $"Bed {prevBedCode} ({prevBangsalName}) sedang dalam status pembersihan (Cleaning).");
                    }

                    if (op.CurrentReadiness is BedReadinessStatusEnum.Blocked or BedReadinessStatusEnum.OutOfService ||
                        op.CurrentBlockerState.IsBlocked ||
                        op.CurrentBlockerState.RestrictionType is BedRestrictionTypeEnum.Maintenance
                            or BedRestrictionTypeEnum.Inspection
                            or BedRestrictionTypeEnum.Safety
                            or BedRestrictionTypeEnum.Operational)
                    {
                        throw new PreviousBedUnavailableException(
                            "PREVIOUS_BED_UNAVAILABLE",
                            prevBedId,
                            "Maintenance",
                            $"Bed {prevBedCode} ({prevBangsalName}) sedang dalam status perbaikan/maintenance.");
                    }
                }
            }
        }

        private void RestorePreviousBedAndBabies(
            PakaiBedModel previousBed,
            PakaiBedModel cancelledBed,
            IReadOnlyCollection<string> babyRegIds,
            string userId,
            DateTime occurredAt)
        {
            previousBed.RestoreActive(userId, occurredAt);
            _pakaiBedRepo.SaveChanges(previousBed);

            var prevBedId = (previousBed.Bed?.BedId ?? string.Empty).Trim();
            if (_bedOperationalRepo != null && !string.IsNullOrWhiteSpace(prevBedId))
            {
                var maybePrevBedOp = _bedOperationalRepo.LoadEntity(BedOperationalModel.Key(prevBedId));
                if (maybePrevBedOp.HasValue)
                {
                    var updatedPrevBedOp = maybePrevBedOp.Value.AdvanceOccupancyEpoch();
                    _bedOperationalRepo.SaveChanges(updatedPrevBedOp);
                }
            }

            if (string.IsNullOrWhiteSpace(prevBedId))
                return;

            foreach (var babyRegId in babyRegIds)
            {
                if (string.Equals(babyRegId, cancelledBed.Reg.RegId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var babyHistory = _pakaiBedRepo.ListData(RegModel.Key(babyRegId))?.ToList() ?? [];
                var prevBabyBed = babyHistory
                    .Where(x =>
                        !x.AuditTrail.IsVoided &&
                        string.Equals(x.Bed?.BedId?.Trim(), prevBedId, StringComparison.OrdinalIgnoreCase) &&
                        x.Periode.Keluar.Timestamp != DateTime.MinValue &&
                        x.Periode.Keluar.Timestamp.Date < EmptyKeluarDate &&
                        x.Periode.Keluar.Timestamp <= cancelledBed.Periode.Masuk.Timestamp)
                    .OrderByDescending(x => x.Periode.Keluar.Timestamp)
                    .ThenByDescending(x => x.Periode.Masuk.Timestamp)
                    .FirstOrDefault();

                if (prevBabyBed != null)
                {
                    prevBabyBed.RestoreActive(userId, occurredAt);
                    _pakaiBedRepo.SaveChanges(prevBabyBed);
                }
            }
        }

        private string ResolveBangsalId(string? bedId, string? layananId)
        {
            var bangsalId = string.Empty;
            if (_bedRepo != null && !string.IsNullOrWhiteSpace(bedId))
            {
                var maybeBed = _bedRepo.LoadEntity(BedType.Key(bedId.Trim()));
                if (maybeBed.HasValue && !string.IsNullOrWhiteSpace(maybeBed.Value.Bangsal?.BangsalId) && maybeBed.Value.Bangsal.BangsalId != "-")
                {
                    bangsalId = maybeBed.Value.Bangsal.BangsalId;
                }
            }

            if (string.IsNullOrWhiteSpace(bangsalId) && _bangsalRepo != null && !string.IsNullOrWhiteSpace(layananId))
            {
                var maybeDirectBangsal = _bangsalRepo.LoadEntity(BangsalType.Key(layananId));
                if (maybeDirectBangsal.HasValue && !string.IsNullOrWhiteSpace(maybeDirectBangsal.Value.BangsalId) && maybeDirectBangsal.Value.BangsalId != "-")
                {
                    bangsalId = maybeDirectBangsal.Value.BangsalId;
                }
                else
                {
                    var listBangsal = _bangsalRepo.ListData(LayananType.Key(layananId));
                    var firstBangsal = listBangsal?.FirstOrDefault();
                    if (firstBangsal != null && !string.IsNullOrWhiteSpace(firstBangsal.BangsalId) && firstBangsal.BangsalId != "-")
                    {
                        bangsalId = firstBangsal.BangsalId;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(bangsalId))
            {
                bangsalId = layananId ?? string.Empty;
            }

            return bangsalId;
        }

        private List<RoomChargeModel> GetActiveRoomChargesForPakaiBed(string regId, string pakaiBedId)
        {
            if (_roomChargeRepo == null || string.IsNullOrWhiteSpace(regId) || string.IsNullOrWhiteSpace(pakaiBedId))
                return [];

            var targetPakaiBedId = pakaiBedId.Trim();
            return (_roomChargeRepo.ListDataByReg(regId) ?? [])
                .Where(rc => string.Equals(rc.PakaiBedId?.Trim(), targetPakaiBedId, StringComparison.OrdinalIgnoreCase)
                          && (rc.RoomChargeStatus == RoomChargeStatusEnum.Posted || rc.RoomChargeStatus == RoomChargeStatusEnum.Adjusted))
                .ToList();
        }

        private void VoidActiveRoomChargesForPakaiBed(
            IReadOnlyCollection<RoomChargeModel> activeRoomCharges,
            IReadOnlyDictionary<string, TataRekeningModel?> preloadedTataRekening,
            string userId,
            string voidReason,
            DateTime occurredAt)
        {
            if (_roomChargeRepo == null || activeRoomCharges.Count == 0)
                return;

            foreach (var rc in activeRoomCharges)
            {
                rc.Reverse(userId, voidReason, occurredAt);
                _roomChargeRepo.SaveChanges(rc);
                CleanupRoomChargeBilling(rc, preloadedTataRekening);
            }
        }

        private void CleanupRoomChargeBilling(
            RoomChargeModel sourceCharge,
            IReadOnlyDictionary<string, TataRekeningModel?> preloadedTataRekening)
        {
            var rawId = string.IsNullOrWhiteSpace(sourceCharge.BillingItemRefId)
                ? sourceCharge.RoomChargeId
                : sourceCharge.BillingItemRefId;
            var billingId = rawId.Length > 15 ? rawId[..15] : rawId;

            if (_tataRekeningRepo != null)
            {
                preloadedTataRekening.TryGetValue(sourceCharge.RegId, out var tataRekening);

                if (tataRekening != null)
                {
                    var matchedBill = tataRekening.ListTrsBill
                        .FirstOrDefault(x => string.Equals(x.TrsBillingId, billingId, StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(x.TrsBillingId, rawId, StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(x.TrsBillingId, sourceCharge.RoomChargeId, StringComparison.OrdinalIgnoreCase)
                                          || x.TrsBillingId.StartsWith(billingId, StringComparison.OrdinalIgnoreCase)
                                          || (billingId.Length > 0 && billingId.StartsWith(x.TrsBillingId, StringComparison.OrdinalIgnoreCase)));

                    if (matchedBill != null)
                    {
                        tataRekening.DeleteBill(matchedBill.TrsBillingId);
                        _tataRekeningRepo.SaveChanges(tataRekening);
                    }
                    else
                    {
                        tataRekening.EnsureCanDeleteBill();
                    }
                }
            }

            if (_trsBillingRepo != null)
            {
                try
                {
                    _trsBillingRepo.DeleteEntity(TrsBillType.Key(billingId));
                    if (!string.Equals(rawId, billingId, StringComparison.OrdinalIgnoreCase))
                    {
                        _trsBillingRepo.DeleteEntity(TrsBillType.Key(rawId));
                    }
                    if (!string.Equals(sourceCharge.RoomChargeId, billingId, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(sourceCharge.RoomChargeId, rawId, StringComparison.OrdinalIgnoreCase))
                    {
                        _trsBillingRepo.DeleteEntity(TrsBillType.Key(sourceCharge.RoomChargeId));
                    }
                }
                catch
                {
                    // In case billing ledger item projection encounters legacy schema constraints or was already deleted
                }
            }
        }

        private async Task HandleCancelBabyScopeAsync(PakaiBedModel saved, PakaiBedVoidCommand request, CancellationToken cancellationToken)
        {
            var occurredAt = _tglJamProvider.Now;
            var affectedBangsalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Resolve baby RegIds
            var babyRegIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_pakaiBedDal != null)
            {
                var dalBabies = await _pakaiBedDal.GetRoomingInBabyRegIdsAsync(request.PakaiBedId);
                if (dalBabies != null)
                {
                    foreach (var bReg in dalBabies.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        babyRegIds.Add(bReg.Trim());
                    }
                }
            }
            else if (_pakaiBedRepo != null)
            {
                var repoBabies = await _pakaiBedRepo.GetRoomingInBabyRegIdsAsync(request.PakaiBedId);
                if (repoBabies != null)
                {
                    foreach (var bReg in repoBabies.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        babyRegIds.Add(bReg.Trim());
                    }
                }
            }

            if (babyRegIds.Count == 0 && saved.Tarif == 0)
            {
                babyRegIds.Add(saved.Reg.RegId);
            }

            // 2. Zero-Transaction Invariant Guard: check non-voided tindakan & BHP scoped to target pakaiBedId
            if (_tindakanRepo != null || _bhpRanapRepo != null)
            {
                foreach (var babyRegId in babyRegIds)
                {
                    var (targetPakaiBedIds, targetLayananId, targetTglJamIn) = await ResolveBabyScopeTargetAsync(saved, babyRegId);

                    if (HasActiveTransactions(babyRegId, targetPakaiBedIds, targetLayananId, targetTglJamIn))
                    {
                        throw new InvalidOperationException("Tindakan bayi harus dibatalkan/void terlebih dahulu sebelum membatalkan penempatan.");
                    }
                }
            }

            // 3. Billing Lock Check for baby
            if (_billingLockChecker != null)
            {
                foreach (var babyRegId in babyRegIds)
                {
                    if (_billingLockChecker.CheckIsBillingLocked(babyRegId))
                    {
                        throw new BillingLockedException(babyRegId);
                    }
                }
            }

            // 4. Update domain model state if saved is the baby itself
            if (saved.Tarif == 0)
            {
                saved.Void(request.UserId, occurredAt);
                _pakaiBedRepo.SaveChanges(saved);
            }

            // 5. Void in DAL (only voids baby records and cleans up rooming in link)
            if (_pakaiBedDal != null)
            {
                var dalBangsals = await _pakaiBedDal.VoidRoomingInBabyAsync(request.PakaiBedId, request.UserId, request.VoidReason, occurredAt);
                if (dalBangsals != null)
                {
                    foreach (var b in dalBangsals.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        affectedBangsalIds.Add(b.Trim());
                    }
                }
            }

            // 6. Revert Waiting List for baby
            if (_waitingListRepo != null)
            {
                BangsalReff? targetBangsal = null;
                if (_bedRepo != null && _bangsalRepo != null && !string.IsNullOrWhiteSpace(saved.Bed?.BedId))
                {
                    var maybeBed = _bedRepo.LoadEntity(BedType.Key(saved.Bed.BedId));
                    if (maybeBed.HasValue && !string.IsNullOrWhiteSpace(maybeBed.Value.Bangsal?.BangsalId) && maybeBed.Value.Bangsal.BangsalId != "-")
                    {
                        var maybeBsl = _bangsalRepo.LoadEntity(BangsalType.Key(maybeBed.Value.Bangsal.BangsalId));
                        if (maybeBsl.HasValue)
                        {
                            targetBangsal = maybeBsl.Value.ToReff();
                        }
                    }
                }
                targetBangsal ??= new BangsalReff(saved.Layanan.LayananId, saved.Layanan.LayananName);

                foreach (var babyRegId in babyRegIds)
                {
                    var babyWlList = _waitingListRepo.ListByRegId(babyRegId)?.ToList() ?? [];
                    var activeBabyWl = babyWlList.FirstOrDefault(x => x.WaitingListStatus == WaitingListStatusEnum.Waiting);

                    if (activeBabyWl != null)
                    {
                        if (!string.IsNullOrWhiteSpace(activeBabyWl.Bangsal?.BangsalId))
                        {
                            affectedBangsalIds.Add(activeBabyWl.Bangsal.BangsalId.Trim());
                        }
                    }
                    else
                    {
                        var placedBabyWl = babyWlList.FirstOrDefault(x => x.WaitingListStatus == WaitingListStatusEnum.Placed);
                        if (placedBabyWl != null)
                        {
                            var revertedBabyWl = placedBabyWl.RevertToWaiting(request.UserId, occurredAt);
                            _waitingListRepo.SaveChanges(revertedBabyWl);
                            if (!string.IsNullOrWhiteSpace(revertedBabyWl.Bangsal?.BangsalId))
                            {
                                affectedBangsalIds.Add(revertedBabyWl.Bangsal.BangsalId.Trim());
                            }
                        }
                        else if (!babyWlList.Any(x => x.WaitingListStatus == WaitingListStatusEnum.Waiting || x.WaitingListStatus == WaitingListStatusEnum.Reserved))
                        {
                            if (_regRepo != null)
                            {
                                var maybeBabyReg = _regRepo.LoadEntity(RegModel.Key(babyRegId));
                                if (maybeBabyReg.HasValue && maybeBabyReg.Value.IsAktif)
                                {
                                    var babyReg = maybeBabyReg.Value;
                                    var babyKelas = babyReg.Kelas != null && babyReg.Kelas.KelasId != "-"
                                        ? babyReg.Kelas
                                        : (saved.Kelas != null && saved.Kelas.KelasId != "-" ? saved.Kelas : new KelasReff("-", "-"));
                                    var babyDokter = babyReg.Dokter != null
                                        ? new DokterReff(babyReg.Dokter.PpaId, babyReg.Dokter.PpaName)
                                        : new DokterReff("-", "-");
                                    var babyLayanan = saved.Layanan != null
                                        ? new LayananReff(saved.Layanan.LayananId, saved.Layanan.LayananName)
                                        : new LayananReff("-", "-");

                                    var fallbackBabyWl = WaitingListModel.Create(
                                        babyReg.RegId,
                                        babyReg.Pasien,
                                        babyKelas,
                                        targetBangsal,
                                        ArrivalSourceTypeEnum.Adm,
                                        babyLayanan,
                                        babyDokter,
                                        ClinicalUrgencyEnum.Routine,
                                        "Batal Check-in Rawat Gabung",
                                        priority: 0,
                                        auditUserId: request.UserId,
                                        createdAt: occurredAt);

                                    _waitingListRepo.Save(fallbackBabyWl);
                                    if (!string.IsNullOrWhiteSpace(fallbackBabyWl.Bangsal?.BangsalId))
                                    {
                                        affectedBangsalIds.Add(fallbackBabyWl.Bangsal.BangsalId.Trim());
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // 7. EMR Gateway Discharge
            if (_emr20Gateway != null)
            {
                foreach (var babyRegId in babyRegIds)
                {
                    await _emr20Gateway.DischargeRegRanapAsync(babyRegId, isGabung: true, cancellationToken);
                }
            }

            // 8. SignalR event notifications
            if (_eventPublisher != null)
            {
                var bangsalId = string.Empty;
                if (_bedRepo != null && !string.IsNullOrWhiteSpace(saved.Bed?.BedId))
                {
                    var maybeBed = _bedRepo.LoadEntity(BedType.Key(saved.Bed.BedId));
                    if (maybeBed.HasValue && !string.IsNullOrWhiteSpace(maybeBed.Value.Bangsal?.BangsalId) && maybeBed.Value.Bangsal.BangsalId != "-")
                    {
                        bangsalId = maybeBed.Value.Bangsal.BangsalId;
                    }
                }
                if (string.IsNullOrWhiteSpace(bangsalId))
                {
                    bangsalId = saved.Layanan?.LayananId ?? string.Empty;
                }

                var voidBedId = (saved.Bed?.BedId ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(bangsalId) && !string.IsNullOrWhiteSpace(voidBedId))
                {
                    // Mother is still in the bed, so status remains Occupied
                    await _eventPublisher.PublishBedStatusChangedAsync(bangsalId, voidBedId, "Occupied", cancellationToken: cancellationToken);
                    await _eventPublisher.PublishWaitingListUpdatedAsync(bangsalId, cancellationToken);
                }

                foreach (var extraBangsalId in affectedBangsalIds)
                {
                    if (!string.IsNullOrWhiteSpace(extraBangsalId) &&
                        !string.Equals(extraBangsalId, bangsalId?.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        await _eventPublisher.PublishWaitingListUpdatedAsync(extraBangsalId, cancellationToken);
                    }
                }
            }

            // 9. Audit Log
            var snapshotJson = AuditLogSnapshotJson.Serialize(saved);
            var auditInfo = new AuditInfoType(request.UserId, occurredAt);
            var audit = CreateAudit(saved, snapshotJson, request, customReason: $"[Batal Rawat Gabung Bayi] {request.VoidReason}", customAuditInfo: auditInfo);
            _auditRepo.SaveChanges(audit);
        }

        private async Task<(HashSet<string> TargetPakaiBedIds, string? TargetLayananId, DateTime TargetTglJamIn)> ResolveBabyScopeTargetAsync(
            PakaiBedModel saved,
            string babyRegId)
        {
            var targetPakaiBedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (saved.Tarif == 0 && string.Equals(saved.Reg.RegId, babyRegId, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(saved.PakaiBedId))
                    targetPakaiBedIds.Add(saved.PakaiBedId.Trim());
                return (targetPakaiBedIds, saved.Layanan?.LayananId?.Trim(), saved.Periode.Masuk.Timestamp);
            }

            PakaiBedModel? activeBabyBed = null;
            var babyBeds = _pakaiBedRepo.ListData(RegModel.Key(babyRegId))?.ToList();
            if (babyBeds != null && babyBeds.Count > 0)
            {
                activeBabyBed = babyBeds.FirstOrDefault(b =>
                    !b.AuditTrail.IsVoided
                    && (b.Periode.Keluar.Timestamp == default || b.Periode.Keluar.Timestamp.Year >= 3000)
                    && (string.IsNullOrWhiteSpace(saved.Bed?.BedId)
                        || string.Equals(b.Bed?.BedId?.Trim(), saved.Bed.BedId.Trim(), StringComparison.OrdinalIgnoreCase)));
            }

            if (activeBabyBed != null)
            {
                if (!string.IsNullOrWhiteSpace(activeBabyBed.PakaiBedId))
                    targetPakaiBedIds.Add(activeBabyBed.PakaiBedId.Trim());
                return (targetPakaiBedIds, activeBabyBed.Layanan?.LayananId?.Trim(), activeBabyBed.Periode.Masuk.Timestamp);
            }

            if (!string.IsNullOrWhiteSpace(saved.Bed?.BedId))
            {
                var trsIds = await _pakaiBedRepo.GetRoomingInBabyTrsIdsAsync(saved.Bed.BedId, babyRegId);
                if (trsIds != null)
                {
                    foreach (var trsId in trsIds.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        targetPakaiBedIds.Add(trsId.Trim());
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(saved.PakaiBedId))
                targetPakaiBedIds.Add(saved.PakaiBedId.Trim());

            return (targetPakaiBedIds, saved.Layanan?.LayananId?.Trim(), saved.Periode.Masuk.Timestamp);
        }

        private async Task<HashSet<string>> ResolveRoomingInBabyRegIdsAsync(string pakaiBedId)
        {
            var babyRegIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_pakaiBedDal != null)
            {
                var dalBabies = await _pakaiBedDal.GetRoomingInBabyRegIdsAsync(pakaiBedId);
                if (dalBabies != null)
                {
                    foreach (var bReg in dalBabies.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        babyRegIds.Add(bReg.Trim());
                    }
                }
            }
            else if (_pakaiBedRepo != null)
            {
                var repoBabies = await _pakaiBedRepo.GetRoomingInBabyRegIdsAsync(pakaiBedId);
                if (repoBabies != null)
                {
                    foreach (var bReg in repoBabies.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        babyRegIds.Add(bReg.Trim());
                    }
                }
            }

            return babyRegIds;
        }

        private bool HasActiveTransactions(
            string regId,
            IReadOnlyCollection<string> targetPakaiBedIds,
            string? targetLayananId,
            DateTime targetTglJamIn)
        {
            if (_tindakanRepo != null)
            {
                var tdkJualList = _tindakanRepo.ListDataTdkJual(RegModel.Key(regId));
                if (tdkJualList != null && tdkJualList.Any(t => IsTransactionMatchingPakaiBed(
                        t.PakaiBedId,
                        t.Layanan?.LayananId,
                        t.TransaksiDate,
                        targetPakaiBedIds,
                        targetLayananId,
                        targetTglJamIn)))
                {
                    return true;
                }

                var tindakanList = _tindakanRepo.ListData(RegModel.Key(regId));
                if (tindakanList != null && tindakanList.Any(t => IsTransactionMatchingPakaiBed(
                        t.PakaiBedId,
                        t.Layanan?.LayananId,
                        t.TindakanDate,
                        targetPakaiBedIds,
                        targetLayananId,
                        targetTglJamIn)))
                {
                    return true;
                }
            }

            if (_bhpRanapRepo != null)
            {
                var existingBhp = _bhpRanapRepo.ListData(RegModel.Key(regId));
                if (existingBhp != null && existingBhp.Any(b => !b.IsVoid && IsTransactionMatchingPakaiBed(
                        b.PakaiBedId,
                        b.LayananId,
                        b.CreatedDateTime,
                        targetPakaiBedIds,
                        targetLayananId,
                        targetTglJamIn)))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsTransactionMatchingPakaiBed(
            string? itemPakaiBedId,
            string? itemLayananId,
            DateTime itemDate,
            IReadOnlyCollection<string> targetPakaiBedIds,
            string? targetLayananId,
            DateTime targetTglJamIn)
        {
            if (!string.IsNullOrWhiteSpace(itemPakaiBedId))
            {
                return targetPakaiBedIds.Contains(itemPakaiBedId.Trim());
            }

            if (!string.IsNullOrWhiteSpace(itemLayananId) && !string.IsNullOrWhiteSpace(targetLayananId))
            {
                if (!string.Equals(itemLayananId.Trim(), targetLayananId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return targetTglJamIn == default || itemDate >= targetTglJamIn;
        }

        private AuditLog CreateAudit(PakaiBedModel pkb, string snapShotJson, PakaiBedVoidCommand cmd, string? customReason = null, AuditInfoType? customAuditInfo = null)
        {
            var auditInfo = customAuditInfo ?? pkb.AuditTrail.Voided;
            var reason = customReason ?? cmd.VoidReason;
            var result = AuditLog.Create(
                auditInfo,
                actionType: "VOID",
                entityName: nameof(PakaiBedModel),
                entityId: pkb.PakaiBedId,
                reason: reason,
                originalDataJson: snapShotJson,
                correlationId: pkb.Reg.RegId,
                clientIpAddress: cmd.RemoteIpAddress,
                userAgent: cmd.UserAgent
                );
            return result;
        }
    }
}
