using Ardalis.GuardClauses;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AccountingContext.JurnalFeature.JkAgg;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using MediatR;
using Microsoft.Extensions.Logging;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

public record TdkCreateTindakanByOrderReq(
    string RegId,
    string LayananId,
    string ChartId,
    string ChartOrderId,
    string UserId,
    IReadOnlyCollection<string>? FilterChartOrderItemIds = null) : IRequest<TdkCreateTindakanByOrderResponse>, IRegKey, ILayananKey;

public record TdkCreateTindakanByOrderResponse(
    IEnumerable<string> ListTindakanId);

public class TdkCreateTindakanByOrderHandler : IRequestHandler<TdkCreateTindakanByOrderReq, TdkCreateTindakanByOrderResponse>
{
    private const int MaxTindakanIdLength = 10;
    private const int MaxUserIdLength = 10;

    private readonly ITindakanRepo _tindakanRepo;
    private readonly IEmrOrderTdkGateway _emrOrderTdkGateway;
    private readonly IEmrOrderImpleOutboundEnqueueService _emrOrderImpleEnqueueService;
    private readonly IRegRepo _regRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly INilaiTarifRepo _nilaiTarifRepo;
    private readonly IKomponenRepo _komponenRepo;
    private readonly IPpaRepo _ppaRepo;
    private readonly ITarifRepo _tarifRepo;
    private readonly IJaminanRepo _jaminanRepo;
    private readonly ITrsBillingRepo? _trsBillingRepo;
    private readonly IAddBillAppService _addBillAppService;
    private readonly IMapJaminanJkRepo _mapJaminanJkRepo;
    private readonly IJurnalRepo _jurnalRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IBillingLockValidationService _billingLockValidator;
    private readonly ITindakanTimelineRefreshPublisher? _timelineRefreshPublisher;
    private readonly IOrderTdkExecutionLock _orderTdkExecutionLock;
    private readonly ILogger<TdkCreateTindakanByOrderHandler>? _logger;

    public TdkCreateTindakanByOrderHandler(
        ITindakanRepo tindakanRepo,
        IEmrOrderTdkGateway emrOrderTdkGateway,
        IEmrOrderImpleOutboundEnqueueService emrOrderImpleEnqueueService,
        IRegRepo regRepo,
        ILayananRepo layananRepo,
        INilaiTarifRepo nilaiTarifRepo,
        IKomponenRepo komponenRepo,
        IPpaRepo ppaRepo,
        ITarifRepo tarifRepo,
        IJaminanRepo jaminanRepo,
        ITrsBillingRepo? trsBillingRepo,
        IAddBillAppService addBillAppService,
        IMapJaminanJkRepo mapJaminanJkRepo,
        IJurnalRepo jurnalRepo,
        ITglJamProvider tglJamProvider,
        IBillingLockValidationService billingLockValidator,
        ILogger<TdkCreateTindakanByOrderHandler>? logger = null,
        ITindakanTimelineRefreshPublisher? timelineRefreshPublisher = null,
        IOrderTdkExecutionLock? orderTdkExecutionLock = null)
    {
        _tindakanRepo = tindakanRepo;
        _emrOrderTdkGateway = emrOrderTdkGateway;
        _emrOrderImpleEnqueueService = emrOrderImpleEnqueueService;
        _regRepo = regRepo;
        _layananRepo = layananRepo;
        _nilaiTarifRepo = nilaiTarifRepo;
        _komponenRepo = komponenRepo;
        _ppaRepo = ppaRepo;
        _tarifRepo = tarifRepo;
        _jaminanRepo = jaminanRepo;
        _trsBillingRepo = trsBillingRepo;
        _addBillAppService = addBillAppService;
        _mapJaminanJkRepo = mapJaminanJkRepo;
        _jurnalRepo = jurnalRepo;
        _tglJamProvider = tglJamProvider;
        _billingLockValidator = billingLockValidator;
        _logger = logger;
        _timelineRefreshPublisher = timelineRefreshPublisher;
        _orderTdkExecutionLock = orderTdkExecutionLock ?? new NullOrderTdkExecutionLock();
    }

    public TdkCreateTindakanByOrderHandler(
        ITindakanRepo tindakanRepo,
        IEmrOrderTdkGateway emrOrderTdkGateway,
        IEmrOrderImpleOutboundEnqueueService emrOrderImpleEnqueueService,
        IRegRepo regRepo,
        ILayananRepo layananRepo,
        INilaiTarifRepo nilaiTarifRepo,
        IKomponenRepo komponenRepo,
        IPpaRepo ppaRepo,
        ITarifRepo tarifRepo,
        IJaminanRepo jaminanRepo,
        IAddBillAppService addBillAppService,
        IMapJaminanJkRepo mapJaminanJkRepo,
        IJurnalRepo jurnalRepo,
        ITglJamProvider tglJamProvider)
        : this(tindakanRepo, emrOrderTdkGateway, emrOrderImpleEnqueueService,
               regRepo, layananRepo, nilaiTarifRepo, komponenRepo, ppaRepo,
               tarifRepo, jaminanRepo, null, addBillAppService, mapJaminanJkRepo,
               jurnalRepo, tglJamProvider, new NullBillingLockValidationService(), null)
    {
    }

    public async Task<TdkCreateTindakanByOrderResponse> Handle(TdkCreateTindakanByOrderReq request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));
        Guard.Against.NullOrWhiteSpace(request.ChartId, nameof(request.ChartId));
        Guard.Against.NullOrWhiteSpace(request.ChartOrderId, nameof(request.ChartOrderId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var userId = request.UserId.Trim();
        if (userId.Length > MaxUserIdLength)
            throw new ArgumentException($"UserId maksimal {MaxUserIdLength} karakter (panjang saat ini: {userId.Length}).", nameof(request.UserId));

        await _billingLockValidator.EnsureCanModifyBillingAsync(request.RegId, cancellationToken);

        await using var executionLock = await _orderTdkExecutionLock.TryAcquireAsync(
            request.ChartOrderId.Trim(),
            ct: cancellationToken);
        if (executionLock is null)
        {
            _logger?.LogWarning(
                "Order tindakan execution lock timeout for RegId {RegId}, ChartId {ChartId}, ChartOrderId {ChartOrderId}, UserId {UserId}.",
                request.RegId, request.ChartId, request.ChartOrderId, userId);
            throw new TimeoutException(
                $"Gagal memperoleh lock eksekusi untuk Order Tindakan '{request.ChartOrderId}'. Silakan coba lagi.");
        }

        var reg = LoadReg(request);
        var layanan = LoadLayanan(request);
        var jaminanKey = reg.TipeJaminan.TipeJaminanId.Length >= 3
            ? reg.TipeJaminan.TipeJaminanId[..3]
            : reg.TipeJaminan.TipeJaminanId;
        var jaminan = LoadJaminan(JaminanType.Key(jaminanKey));
        var tipeTarifReff = ResolveTipeTarif(reg.JenisReg, jaminan);

        var queryResult = await _emrOrderTdkGateway.GetByChartAsync(request.ChartId.Trim(), cancellationToken);
        if (!queryResult.Success)
            throw new InvalidOperationException(queryResult.ErrorMessage ?? $"Gagal mengambil snapshot order dari EMR25 untuk Chart '{request.ChartId}'.");

        var order = queryResult.Orders.FirstOrDefault(x =>
            string.Equals(x.ChartOrderId?.Trim(), request.ChartOrderId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (order is null)
            throw new KeyNotFoundException($"Order Tindakan '{request.ChartOrderId}' tidak ditemukan pada Chart '{request.ChartId}'.");

        var activeOrderItemIds = new HashSet<string>(
            (_tindakanRepo.ListActiveOrderItemIds(request.RegId.Trim()) ?? [])
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var pendingItems = order.Items
            .Where(x => !string.IsNullOrWhiteSpace(x.ChartOrderItemId) && string.IsNullOrWhiteSpace(x.ImpleId))
            .Where(x => request.FilterChartOrderItemIds is null ||
                        request.FilterChartOrderItemIds.Contains(x.ChartOrderItemId.Trim(), StringComparer.OrdinalIgnoreCase))
            .Where(x => !activeOrderItemIds.Contains(x.ChartOrderItemId.Trim()))
            .ToList();

        if (pendingItems.Count == 0)
            return new TdkCreateTindakanByOrderResponse([]);

        var occurredAt = _tglJamProvider.Now;
        var dokterPpa = ResolveDokterPpa(order.DokterId);
        var mapJaminanJk = LoadMapJmnJk(jaminan);

        var preparedItems = new List<PreparedOrderTindakan>(pendingItems.Count);
        var claimItems = new List<EmrOrderTdkClaimItemReq>(pendingItems.Count);

        foreach (var item in pendingItems)
        {
            var tarifKey = TarifType.Key(item.TarifId);
            var nilaiTarifId = ResolveNilaiTarifId(tarifKey, tipeTarifReff, reg.Kelas);
            if (string.IsNullOrWhiteSpace(nilaiTarifId))
                throw new InvalidOperationException($"Nilai tarif tidak ditemukan untuk Tarif '{item.TarifId}' ({item.TarifName}) pada kelas '{reg.Kelas.KelasId}' dan tipe tarif '{tipeTarifReff.TipeTarifId}'");

            var nilaiTarif = LoadNilaiTarif(NilaiTarifType.Key(nilaiTarifId));
            var tarif = LoadTarif(nilaiTarif);

            var listKomp = ListKomponenTarif(nilaiTarif.ListKomponen.Select(x => x.Komponen)).ToList();
            var listPpa = BuildKomponenPpaList(listKomp, dokterPpa);

            var qty = item.Qty <= 0 ? 1 : item.Qty;
            var tindakan = TindakanModel.Create(reg, layanan, nilaiTarif, listPpa, userId, occurredAt, "", qty, false, null);
            if (tindakan.TindakanId.Length > MaxTindakanIdLength)
                throw new InvalidOperationException($"TindakanId '{tindakan.TindakanId}' melebihi batas maksimal {MaxTindakanIdLength} karakter.");

            var chartOrderItemId = item.ChartOrderItemId.Trim();
            tindakan.SetOrderTdkReff(chartOrderItemId, order.TglJam);

            var trsBilling = _addBillAppService.FromTindakan(tindakan, reg, tarif, jaminan, listKomp, occurredAt);
            var jurnal = tindakan == TindakanModel.Default
                ? JurnalType.Default
                : JurnalType.CreateFromTrsBilling(trsBilling, layanan, mapJaminanJk);

            preparedItems.Add(new PreparedOrderTindakan(tindakan, trsBilling, jurnal));
            claimItems.Add(new EmrOrderTdkClaimItemReq(chartOrderItemId, item.TarifId, tindakan.TindakanId));
        }

        var claimChartId = string.IsNullOrWhiteSpace(order.ChartId) ? request.ChartId.Trim() : order.ChartId.Trim();
        var claimOrderId = string.IsNullOrWhiteSpace(order.ChartOrderId) ? request.ChartOrderId.Trim() : order.ChartOrderId.Trim();
        var claimResult = await _emrOrderTdkGateway.ClaimAsync(claimChartId, claimOrderId, claimItems, cancellationToken);
        if (!claimResult.IsSuccess)
        {
            throw claimResult.Status switch
            {
                EmrOrderTdkClaimStatus.NotFound => new KeyNotFoundException(
                    claimResult.ErrorMessage ?? $"Order Tindakan '{claimOrderId}' tidak ditemukan di EMR25."),
                EmrOrderTdkClaimStatus.Conflict => new InvalidOperationException(
                    claimResult.ErrorMessage ?? $"Order Tindakan '{claimOrderId}' sudah diklaim atau dieksekusi sebelumnya."),
                _ => new InvalidOperationException(
                    claimResult.ErrorMessage ?? $"Gagal melakukan klaim Order Tindakan '{claimOrderId}' ke EMR25 ({claimResult.Status}).")
            };
        }

        try
        {
            using var trans = TransHelper.NewScope();

            foreach (var prepared in preparedItems)
            {
                _tindakanRepo.SaveChanges(prepared.Tindakan);
                if (_trsBillingRepo != null)
                {
                    _trsBillingRepo.SaveChanges(prepared.TrsBilling);
                }
                _jurnalRepo.SaveChanges(prepared.Jurnal);
            }

            trans.Complete();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex,
                "Bilreg DB commit failed after EMR25 claim for RegId {RegId}, ChartId {ChartId}, ChartOrderId {ChartOrderId}. Compensating {Count} claimed items.",
                request.RegId, claimChartId, claimOrderId, claimItems.Count);

            await CompensateClaimedItemsAsync(request.RegId, claimItems, occurredAt);
            throw;
        }

        if (_timelineRefreshPublisher != null)
        {
            await _timelineRefreshPublisher.PublishRefreshHint(
                request.RegId.Trim(),
                request.LayananId.Trim(),
                "OrderExecuted",
                cancellationToken);
        }

        return new TdkCreateTindakanByOrderResponse(preparedItems.Select(x => x.Tindakan.TindakanId).ToList());
    }

    private sealed record PreparedOrderTindakan(TindakanModel Tindakan, TrsBillType TrsBilling, JurnalType Jurnal);

    #region PRIVATE-HELPERS
    private async Task CompensateClaimedItemsAsync(
        string regId,
        IReadOnlyCollection<EmrOrderTdkClaimItemReq> claimItems,
        DateTime occurredAt)
    {
        foreach (var claimed in claimItems)
        {
            var compensatedSynchronously = false;
            try
            {
                var deleteResult = await _emrOrderTdkGateway.DeleteImplementationAsync(
                    claimed.ImpleId,
                    claimed.ChartOrderItemId,
                    CancellationToken.None);

                compensatedSynchronously = deleteResult.Success;
                if (!deleteResult.Success)
                {
                    _logger?.LogWarning(
                        "Synchronous compensation failed for ImpleId {ImpleId}, ChartOrderItemId {ChartOrderItemId}: {Error}. Enqueueing outbound delete.",
                        claimed.ImpleId, claimed.ChartOrderItemId, deleteResult.ErrorMessage);
                }
            }
            catch (Exception compEx)
            {
                _logger?.LogWarning(compEx,
                    "Synchronous compensation threw for ImpleId {ImpleId}, ChartOrderItemId {ChartOrderItemId}. Enqueueing outbound delete.",
                    claimed.ImpleId, claimed.ChartOrderItemId);
            }

            if (!compensatedSynchronously)
            {
                try
                {
                    _emrOrderImpleEnqueueService.EnqueueDelete(
                        regId,
                        claimed.ChartOrderItemId,
                        claimed.ImpleId,
                        createdAt: occurredAt);
                }
                catch (Exception enqueueEx)
                {
                    _logger?.LogError(enqueueEx,
                        "Failed to enqueue compensation delete for ImpleId {ImpleId}, ChartOrderItemId {ChartOrderItemId}.",
                        claimed.ImpleId, claimed.ChartOrderItemId);
                }
            }
        }
    }

    private PpaType? ResolveDokterPpa(string? dokterId)
    {
        if (string.IsNullOrWhiteSpace(dokterId) || dokterId == "-")
            return null;

        var ppaOpt = _ppaRepo.LoadEntity(PpaType.Key(dokterId.Trim()));
        return ppaOpt.HasValue ? ppaOpt.Value : null;
    }

    private static List<KomponenPpaView> BuildKomponenPpaList(IEnumerable<KomponenType> listKomp, PpaType? dokterPpa)
    {
        var listPpa = new List<KomponenPpaView>();
        if (dokterPpa is null)
            return listPpa;

        foreach (var komp in listKomp)
        {
            if (komp.ListSatTugas.Any() && komp.IsValidPpa(dokterPpa))
            {
                listPpa.Add(new KomponenPpaView(komp, dokterPpa));
            }
        }

        return listPpa;
    }

    private RegModel LoadReg(IRegKey key)
    {
        var result = _regRepo.LoadEntity(key)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Register {key.RegId} not found")
            );

        return !result.IsAktif
            ? throw new ArgumentException($"Register '{key.RegId}' tidak aktif")
            : result;
    }

    private LayananType LoadLayanan(ILayananKey lynKey)
    {
        return _layananRepo.LoadEntity(lynKey)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Layanan {lynKey.LayananId} not found")
            );
    }

    private NilaiTarifType LoadNilaiTarif(INilaiTarifKey nilaiKey)
    {
        return _nilaiTarifRepo.LoadEntity(nilaiKey)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException("Nilai Tarif invalid")
            );
    }

    private TarifType LoadTarif(ITarifKey tarifKey)
    {
        return _tarifRepo.LoadEntity(tarifKey)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException("Tarif invalid")
            );
    }

    private JaminanType LoadJaminan(IJaminanKey jaminan)
    {
        return _jaminanRepo.LoadEntity(jaminan)
            .Match(
                onSome: x => x,
                onNone: () => jaminan.JaminanId == "000" ? JaminanType.Umum : JaminanType.Default
            );
    }

    private IEnumerable<KomponenType> ListKomponenTarif(IEnumerable<IKomponenKey> listKey)
    {
        return _komponenRepo.ListData(listKey)?.ToList() ?? [];
    }

    private MapJaminanJkType LoadMapJmnJk(IJaminanKey key)
    {
        return _mapJaminanJkRepo.LoadEntity(key)
            .Match(
                onSome: x => x,
                onNone: () => MapJaminanJkType.Default
            );
    }

    private static TipeTarifReff ResolveTipeTarif(JenisRegEnum jenisReg, JaminanType jaminan)
    {
        return jenisReg switch
        {
            JenisRegEnum.RegJalan or JenisRegEnum.Darurat
                => new TipeTarifReff(jaminan.TipeTarif.Rajal.TipeTarifId, jaminan.TipeTarif.Rajal.TipeTarifName),

            JenisRegEnum.RegInap
                => new TipeTarifReff(jaminan.TipeTarif.Ranap.TipeTarifId, jaminan.TipeTarif.Ranap.TipeTarifName),

            _ => new TipeTarifReff("-", "-")
        };
    }

    private string ResolveNilaiTarifId(ITarifKey tarifKey, ITipeTarifKey tipeTarifKey, IKelasKey kelasKey)
    {
        if (string.IsNullOrWhiteSpace(tarifKey.TarifId) || tarifKey.TarifId == "-")
            return string.Empty;

        // 1. Exact match (Tarif + TipeTarif Pasien + Kelas Pasien)
        var primaryKey = NilaiTarifType.KeyComposite(tarifKey, tipeTarifKey, kelasKey);
        var primaryOpt = _nilaiTarifRepo.LoadEntity(primaryKey);
        if (primaryOpt.HasValue && !string.IsNullOrWhiteSpace(primaryOpt.Value.NilaiTarifId) && primaryOpt.Value.NilaiTarifId != "-")
            return primaryOpt.Value.NilaiTarifId;

        // 2. Patient's Kelas with standard UMUM
        var umumKelasKey = NilaiTarifType.KeyComposite(tarifKey, TipeTarifType.Key("UMUM"), kelasKey);
        var umumKelasOpt = _nilaiTarifRepo.LoadEntity(umumKelasKey);
        if (umumKelasOpt.HasValue && !string.IsNullOrWhiteSpace(umumKelasOpt.Value.NilaiTarifId) && umumKelasOpt.Value.NilaiTarifId != "-")
            return umumKelasOpt.Value.NilaiTarifId;

        // 3. Standard UMUM / Kelas III
        var umumK3Key = NilaiTarifType.KeyComposite(tarifKey, TipeTarifType.Key("UMUM"), KelasType.Key("III"));
        var umumK3Opt = _nilaiTarifRepo.LoadEntity(umumK3Key);
        if (umumK3Opt.HasValue && !string.IsNullOrWhiteSpace(umumK3Opt.Value.NilaiTarifId) && umumK3Opt.Value.NilaiTarifId != "-")
            return umumK3Opt.Value.NilaiTarifId;

        // 4. Standard RJ / Kelas III
        var rjK3Key = NilaiTarifType.KeyComposite(tarifKey, TipeTarifType.Key("RJ"), KelasType.Key("III"));
        var rjK3Opt = _nilaiTarifRepo.LoadEntity(rjK3Key);
        if (rjK3Opt.HasValue && !string.IsNullOrWhiteSpace(rjK3Opt.Value.NilaiTarifId) && rjK3Opt.Value.NilaiTarifId != "-")
            return rjK3Opt.Value.NilaiTarifId;

        // 5. Default/Default ("-", "-")
        var fallbackKey = NilaiTarifType.KeyComposite(tarifKey, TipeTarifType.Default, KelasType.Default);
        var fallbackOpt = _nilaiTarifRepo.LoadEntity(fallbackKey);
        if (fallbackOpt.HasValue && !string.IsNullOrWhiteSpace(fallbackOpt.Value.NilaiTarifId) && fallbackOpt.Value.NilaiTarifId != "-")
            return fallbackOpt.Value.NilaiTarifId;

        // 6. First active rate in master for this Tarif
        var firstActiveOpt = _nilaiTarifRepo.LoadFirstActiveRate(tarifKey);
        if (firstActiveOpt.HasValue && !string.IsNullOrWhiteSpace(firstActiveOpt.Value.NilaiTarifId) && firstActiveOpt.Value.NilaiTarifId != "-")
            return firstActiveOpt.Value.NilaiTarifId;

        return string.Empty;
    }
    #endregion
}
