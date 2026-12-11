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
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

public record TdkCreateTindakanByOrderReq(
    string RegId,
    string LayananId,
    IEnumerable<string> ListOrderTdkId,
    string UserId) : IRequest<TdkCreateTindakanByOrderResponse>, IRegKey, ILayananKey;

public record TdkCreateTindakanByOrderResponse(
    IEnumerable<string> ListTindakanId);

public class TdkCreateTindakanByOrderHandler : IRequestHandler<TdkCreateTindakanByOrderReq, TdkCreateTindakanByOrderResponse>
{
    private readonly ITindakanRepo _tindakanRepo;
    private readonly IOrderTdkRepo _orderTdkRepo;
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

    public TdkCreateTindakanByOrderHandler(
        ITindakanRepo tindakanRepo,
        IOrderTdkRepo orderTdkRepo,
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
        IBillingLockValidationService billingLockValidator)
    {
        _tindakanRepo = tindakanRepo;
        _orderTdkRepo = orderTdkRepo;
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
    }

    public TdkCreateTindakanByOrderHandler(
        ITindakanRepo tindakanRepo,
        IOrderTdkRepo orderTdkRepo,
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
        : this(tindakanRepo, orderTdkRepo, regRepo, layananRepo, nilaiTarifRepo,
               komponenRepo, ppaRepo, tarifRepo, jaminanRepo, null,
               addBillAppService, mapJaminanJkRepo, jurnalRepo, tglJamProvider,
               new NullBillingLockValidationService())
    {
    }

    public async Task<TdkCreateTindakanByOrderResponse> Handle(TdkCreateTindakanByOrderReq request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));
        Guard.Against.NullOrWhiteSpace(request.LayananId, nameof(request.LayananId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        const int maxUserIdLength = 10;
        var userId = request.UserId.Trim();
        if (userId.Length > maxUserIdLength)
            throw new ArgumentException($"UserId maksimal {maxUserIdLength} karakter (panjang saat ini: {userId.Length}).", nameof(request.UserId));

        var orderIds = request.ListOrderTdkId?.Distinct().ToList() ?? [];
        if (!orderIds.Any())
            return new TdkCreateTindakanByOrderResponse([]);

        await _billingLockValidator.EnsureCanModifyBillingAsync(request.RegId, cancellationToken);

        var reg = LoadReg(request);
        var layanan = LoadLayanan(request);
        var jaminanKey = reg.TipeJaminan.TipeJaminanId[..3];
        var jaminan = LoadJaminan(JaminanType.Key(jaminanKey));
        var tipeTarifReff = ResolveTipeTarif(reg.JenisReg, jaminan);

        var listCreatedTindakanId = new List<string>();
        var occurredAt = _tglJamProvider.Now;

        using var trans = TransHelper.NewScope();

        foreach (var orderId in orderIds)
        {
            var order = _orderTdkRepo.LoadEntity(OrderTdkModel.Key(orderId))
                .Match(
                    onSome: x => x,
                    onNone: () => throw new KeyNotFoundException($"Order Tindakan {orderId} not found")
                );

            if (order.StatusOrder != StatusOrderEnum.Ordered)
                throw new InvalidOperationException($"Hanya order berstatus Ordered yang dapat dieksekusi. Order '{orderId}' saat ini berstatus: {order.StatusOrder}");

            // Resolusi NilaiTarif 3-dimensi
            var nilaiTarifId = ResolveNilaiTarifId(order.Tarif, tipeTarifReff, reg.Kelas);
            if (string.IsNullOrWhiteSpace(nilaiTarifId))
                throw new InvalidOperationException($"Nilai tarif tidak ditemukan untuk Tarif '{order.Tarif.TarifId}' ({order.Tarif.TarifName}) pada kelas '{reg.Kelas.KelasId}' dan tipe tarif '{tipeTarifReff.TipeTarifId}'");

            var nilaiTarif = LoadNilaiTarif(NilaiTarifType.Key(nilaiTarifId));
            var tarif = LoadTarif(nilaiTarif);

            var listKomp = ListKomponenTarif(nilaiTarif.ListKomponen.Select(x => x.Komponen)).ToList();
            var listPpa = new List<KomponenPpaView>();

            // Default PPA Pelaksana = order.DokterOrder untuk setiap komponen yang mewajibkan PPA
            PpaType? dokterPpa = null;
            if (!string.IsNullOrWhiteSpace(order.DokterOrder.PpaId) && order.DokterOrder.PpaId != "-")
            {
                var ppaOpt = _ppaRepo.LoadEntity(order.DokterOrder);
                if (ppaOpt.HasValue)
                    dokterPpa = ppaOpt.Value;
            }

            foreach (var komp in listKomp)
            {
                if (komp.ListSatTugas.Any() && dokterPpa != null && komp.IsValidPpa(dokterPpa))
                {
                    listPpa.Add(new KomponenPpaView(komp, dokterPpa));
                }
            }

            var qty = order.Qty <= 0 ? 1 : order.Qty;
            var tindakan = TindakanModel.Create(reg, layanan, nilaiTarif, listPpa, userId, occurredAt, "", qty, false, null);
            tindakan.SetOrderTdkReff(order.OrderTdkId, order.OrderTdkDate);

            var trsBilling = _addBillAppService.FromTindakan(tindakan, reg, tarif, jaminan, listKomp, occurredAt);
            var mapJaminanJk = LoadMapJmnJk(jaminan);
            var jurnal = tindakan == TindakanModel.Default
                ? JurnalType.Default
                : JurnalType.CreateFromTrsBilling(trsBilling, layanan, mapJaminanJk);

            _tindakanRepo.SaveChanges(tindakan);
            if (_trsBillingRepo != null)
            {
                _trsBillingRepo.SaveChanges(trsBilling);
            }
            _jurnalRepo.SaveChanges(jurnal);

            order.Execute(userId, occurredAt);
            _orderTdkRepo.SaveChanges(order);

            if (!string.IsNullOrWhiteSpace(order.ReffId))
            {
                _orderTdkRepo.UpsertChartOrderImple(order.ChartId, order.ReffId, tindakan.TindakanId);
            }

            listCreatedTindakanId.Add(tindakan.TindakanId);
        }

        trans.Complete();

        return new TdkCreateTindakanByOrderResponse(listCreatedTindakanId);
    }

    #region PRIVATE-HELPERS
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
