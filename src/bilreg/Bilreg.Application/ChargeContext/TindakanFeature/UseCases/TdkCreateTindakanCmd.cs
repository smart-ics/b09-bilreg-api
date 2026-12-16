using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AccountingContext.JurnalFeature.JkAgg;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PaymentContext.TrsBillingFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

using System.Text.Json.Serialization;

[method: JsonConstructor]
public record TdkCreateTindakanCmd(string RegId,
    string LayananId, string NilaiTarifId, string UserId,
    IEnumerable<TdkCreateTindakanPpaCmd> ListPpa,
    string PakaiBedId = "", int Qty = 1,
    bool IsDiskonDokter = false,
    IEnumerable<TdkCreateTindakanKomponenDiskonCmd>? ListKomponenDiskon = null,
    string OrderTdkId = "") 
    : IRequest<TindakanCreateRespose>, IRegKey, ILayananKey, INilaiTarifKey
{
    public TdkCreateTindakanCmd(string regId, string layananId, string nilaiTarifId, string userId,
        IEnumerable<TdkCreateTindakanPpaCmd> listPpa, int qty, bool isDiskonDokter = false)
        : this(regId, layananId, nilaiTarifId, userId, listPpa, "", qty, isDiskonDokter, null, "")
    {
    }

    public TdkCreateTindakanCmd(string regId, string layananId, string nilaiTarifId, string userId,
        IEnumerable<TdkCreateTindakanPpaCmd> listPpa, string pakaiBedId, int qty, bool isDiskonDokter,
        IEnumerable<TdkCreateTindakanKomponenDiskonCmd>? listKomponenDiskon)
        : this(regId, layananId, nilaiTarifId, userId, listPpa, pakaiBedId, qty, isDiskonDokter, listKomponenDiskon, "")
    {
    }
}

public record TdkCreateTindakanPpaCmd(string KomponenId, string PpaId);
public record TdkCreateTindakanKomponenDiskonCmd(string KomponenId, decimal Diskon);

public record TindakanCreateRespose(string TindakanId);

public class TindakanCreateHandler : IRequestHandler<TdkCreateTindakanCmd, TindakanCreateRespose>
{
    private readonly ITindakanRepo _tindakanRepo;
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
    private readonly ITindakanBomProcessor? _tindakanBomProcessor;
    private readonly IBrgRepo? _brgRepo;
    private readonly IGroupRekRepo? _groupRekRepo;
    private readonly IEmrLabelOutboundEnqueueService? _emrLabelEnqueueService;
    private readonly ITindakanEmrLabelPayloadBuilder? _emrLabelPayloadBuilder;
    private readonly ICurrentUserContext? _currentUserContext;
    private readonly IOrderTdkRepo? _orderTdkRepo;
    private readonly ITindakanTimelineRefreshPublisher? _timelineRefreshPublisher;

    public TindakanCreateHandler(ITindakanRepo tindakanRepo,
        IRegRepo regRepo, ILayananRepo layananRepo, INilaiTarifRepo nilaiTarifRepo,
        IKomponenRepo komponenRepo, IPpaRepo ppaRepo,
        ITarifRepo tarifRepo, IJaminanRepo jaminanRepo,
        ITrsBillingRepo? trsBillingRepo,
        IAddBillAppService addBillAppService, 
        IMapJaminanJkRepo mapJaminanJkRepo, 
        IJurnalRepo jurnalRepo,
        ITglJamProvider tglJamProvider,
        IBillingLockValidationService billingLockValidator,
        ITindakanBomProcessor? tindakanBomProcessor = null,
        IBrgRepo? brgRepo = null,
        IGroupRekRepo? groupRekRepo = null,
        IEmrLabelOutboundEnqueueService? emrLabelEnqueueService = null,
        ITindakanEmrLabelPayloadBuilder? emrLabelPayloadBuilder = null,
        ICurrentUserContext? currentUserContext = null,
        IOrderTdkRepo? orderTdkRepo = null,
        ITindakanTimelineRefreshPublisher? timelineRefreshPublisher = null)
    {
        _tindakanRepo = tindakanRepo;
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
        _tindakanBomProcessor = tindakanBomProcessor;
        _brgRepo = brgRepo;
        _groupRekRepo = groupRekRepo;
        _emrLabelEnqueueService = emrLabelEnqueueService;
        _emrLabelPayloadBuilder = emrLabelPayloadBuilder;
        _currentUserContext = currentUserContext;
        _orderTdkRepo = orderTdkRepo;
        _timelineRefreshPublisher = timelineRefreshPublisher;
    }

    public TindakanCreateHandler(ITindakanRepo tindakanRepo,
        IRegRepo regRepo, ILayananRepo layananRepo, INilaiTarifRepo nilaiTarifRepo,
        IKomponenRepo komponenRepo, IPpaRepo ppaRepo,
        ITarifRepo tarifRepo, IJaminanRepo jaminanRepo,
        ITrsBillingRepo? trsBillingRepo,
        IAddBillAppService addBillAppService, 
        IMapJaminanJkRepo mapJaminanJkRepo, 
        IJurnalRepo jurnalRepo,
        ITglJamProvider tglJamProvider,
        IBillingLockValidationService billingLockValidator)
        : this(tindakanRepo, regRepo, layananRepo, nilaiTarifRepo, komponenRepo, ppaRepo, tarifRepo, jaminanRepo, trsBillingRepo, addBillAppService, mapJaminanJkRepo, jurnalRepo, tglJamProvider, billingLockValidator, null, null, null, null, null, null, null)
    {
    }

    public TindakanCreateHandler(ITindakanRepo tindakanRepo,
        IRegRepo regRepo, ILayananRepo layananRepo, INilaiTarifRepo nilaiTarifRepo,
        IKomponenRepo komponenRepo, IPpaRepo ppaRepo,
        ITarifRepo tarifRepo, IJaminanRepo jaminanRepo,
        IAddBillAppService addBillAppService, 
        IMapJaminanJkRepo mapJaminanJkRepo, 
        IJurnalRepo jurnalRepo,
        ITglJamProvider tglJamProvider)
        : this(tindakanRepo, regRepo, layananRepo, nilaiTarifRepo, komponenRepo, ppaRepo, tarifRepo, jaminanRepo, null, addBillAppService, mapJaminanJkRepo, jurnalRepo, tglJamProvider, new NullBillingLockValidationService(), null, null, null, null, null, null, null)
    {
    }



    public async Task<TindakanCreateRespose> Handle(TdkCreateTindakanCmd request, CancellationToken cancellationToken)
    {
        if (request.ListPpa is null)
            throw new ArgumentException("List PPA tidak boleh null");

        await _billingLockValidator.EnsureCanModifyBillingAsync(request.RegId, cancellationToken);

        //  BUILD
        var reg = LoadReg(request);
        var layanan = LoadLayanan(request);
        var nilaiTarif = LoadNilaiTaif(request);
        var tarif = LoadTarif(nilaiTarif);
        var jaminanKey = reg.TipeJaminan.TipeJaminanId[..3];
        var jaminan = LoadJaminan(JaminanType.Key(jaminanKey));
        
        var listKomp = ListKomponenTarif(nilaiTarif.ListKomponen.Select(x => x.Komponen)).ToList();
        var listPpa = new List<KomponenPpaView>();
        foreach (var item in request.ListPpa)
        {
            if (string.IsNullOrWhiteSpace(item.PpaId))
                continue;

            // Cari komponen yang cocok berdasarkan KomponenId
            var komp = listKomp.FirstOrDefault(x => x.KomponenId == item.KomponenId);

            // Fallback: Jika KomponenId tidak cocok persis (misal dikirim ID generik 'KOMP01' dari FE)
            // Prioritaskan komponen yang memiliki SatTugas (memerlukan PPA)
            if (komp is null)
            {
                komp = listKomp.FirstOrDefault(x => x.ListSatTugas.Any()) 
                    ?? (listKomp.Count == 1 ? listKomp[0] : null);
            }

            if (komp is null || !komp.ListSatTugas.Any())
                continue;

            var ppa = LoadPpa(PpaType.Key(item.PpaId));
            if (!komp.IsValidPpa(ppa))
                continue;

            listPpa.Add(new KomponenPpaView(komp, ppa));
        }

        var occurredAt = _tglJamProvider.Now;
        var qty = request.Qty <= 0 ? 1 : request.Qty;
        var diskonMap = request.ListKomponenDiskon?.ToDictionary(x => x.KomponenId, x => x.Diskon);
        var tindakan = TindakanModel.Create(reg, layanan, nilaiTarif, listPpa, request.UserId, occurredAt, request.PakaiBedId, qty, request.IsDiskonDokter, diskonMap);

        OrderTdkModel? orderTdk = null;
        if (!string.IsNullOrWhiteSpace(request.OrderTdkId))
        {
            if (_orderTdkRepo is null)
                throw new InvalidOperationException("IOrderTdkRepo is not configured for order execution");

            orderTdk = _orderTdkRepo.LoadEntity(OrderTdkModel.Key(request.OrderTdkId))
                .Match(
                    onSome: x => x,
                    onNone: () => throw new KeyNotFoundException($"Order Tindakan {request.OrderTdkId} not found")
                );

            if (orderTdk.StatusOrder != StatusOrderEnum.Ordered)
                throw new InvalidOperationException($"Hanya order berstatus Ordered yang dapat dieksekusi. Status saat ini: {orderTdk.StatusOrder}");

            tindakan.SetOrderTdkReff(orderTdk.OrderTdkId, orderTdk.OrderTdkDate);
            orderTdk.Execute(request.UserId, occurredAt);
        }

        //  WRITE
        using (var trans = TransHelper.NewScope())
        {
            var trsBilling = _addBillAppService.FromTindakan(tindakan, reg, tarif, jaminan, listKomp, occurredAt);
        var mapJaminanJk = LoadMapJmnJk(jaminan);
        var jurnal = tindakan == TindakanModel.Default
            ? JurnalType.Default
            : JurnalType.CreateFromTrsBilling(trsBilling,
                layanan, mapJaminanJk);

        _tindakanRepo.SaveChanges(tindakan);
        if (_trsBillingRepo != null)
        {
            _trsBillingRepo.SaveChanges(trsBilling);
        }
        _jurnalRepo.SaveChanges(jurnal);

        if (orderTdk != null && _orderTdkRepo != null)
        {
            _orderTdkRepo.SaveChanges(orderTdk);
        }

        // BOM Expansion & Stock Allocation / Pending / Separate Billing
        if (_tindakanBomProcessor != null)
        {
            var bomResult = await _tindakanBomProcessor.Process(tindakan, reg, request.UserId, cancellationToken);
            if (bomResult.IsChargeBarang && bomResult.Items.Count > 0)
            {
                foreach (var item in bomResult.Items)
                {
                    GroupRekType? groupRek = null;
                    if (_brgRepo != null && _groupRekRepo != null)
                    {
                        var brg = _brgRepo.LoadEntity(new BrgKey(item.BrgId))
                            .Match(b => b, () => (IBrg?)null);
                        if (brg != null)
                        {
                            groupRek = _groupRekRepo.LoadEntity(GroupRekType.Key(brg.GroupRek.GroupRekId))
                                .Match(g => g, () => (GroupRekType?)null);
                        }
                    }

                    groupRek ??= new GroupRekType(
                        "OBAT",
                        "OBAT/BHP",
                        GroupRekDkType.Default,
                        string.Empty,
                        CoaType.Default,
                        CoaType.Default,
                        CoaType.Default,
                        CoaType.Default,
                        CoaType.Default);

                    var tindakanBarang = new TindakanBarangType(
                        TindakanBarangId: item.TindakanBarangId,
                        TindakanId: tindakan.TindakanId,
                        NoUrut: item.NoUrut,
                        BrgId: item.BrgId,
                        SatuanBomId: item.SatuanBomId,
                        QtyBom: item.QtyBom,
                        SatuanKecilId: item.SatuanKecilId,
                        QtyKecilRequested: item.QtyKecilRequested,
                        QtyKecilDeducted: item.QtyImmediateCut,
                        QtyKecilPending: item.QtyPending,
                        IsChargeBarang: item.IsChargeBarang,
                        HargaJualTotal: item.HargaJualTotal,
                        PakaiBrgId: item.PakaiBrgId,
                        TrsBillingId: item.IsChargeBarang ? $"{tindakan.TindakanId}-B{item.NoUrut:D2}" : string.Empty,
                        IsVoid: false,
                        BrgName: item.BrgName,
                        QtyPending: item.QtyPending);

                    var billBarang = _addBillAppService.FromTindakanBarang(
                        tindakan, tindakanBarang, reg, jaminan, groupRek, occurredAt);

                    var jurnalBarang = JurnalType.CreateFromTrsBilling(billBarang, layanan, mapJaminanJk);
                    _jurnalRepo.SaveChanges(jurnalBarang);
                }
            }
        }

        if (_emrLabelEnqueueService != null && _emrLabelPayloadBuilder != null)
        {
            var labelUserName = _currentUserContext?.TryGetActorUserName() ?? request.UserId;
            var labelPayloadJson = _emrLabelPayloadBuilder.BuildJson(tindakan, labelUserName);
            _emrLabelEnqueueService.EnqueueOrUpdate(
                regId: tindakan.Reg.RegId,
                reffId: tindakan.TindakanId,
                labelTypeId: EmrLabelTypeEnum.MedicalProcedure.ToCode(),
                sourceContext: TindakanEmrLabelDeliveredHandler.SOURCE_CONTEXT,
                payloadJson: labelPayloadJson,
                createdAt: occurredAt);
        }
        trans.Complete();
        }

        if (_timelineRefreshPublisher != null)
        {
            await _timelineRefreshPublisher.PublishRefreshHint(
                tindakan.Reg.RegId,
                tindakan.Layanan.LayananId,
                "TindakanCreated",
                cancellationToken);
        }

        //  RESPONSE
        return new TindakanCreateRespose(tindakan.TindakanId);
    }

    #region PRIVATE-HELPER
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
        var layanan = _layananRepo.LoadEntity(lynKey)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Layanan {lynKey.LayananId} not found")
            );
        return layanan;  
    }
    
    private NilaiTarifType LoadNilaiTaif(INilaiTarifKey nilaiKey)
    {
        var nilaiTarif = _nilaiTarifRepo.LoadEntity(nilaiKey)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Nilai Tarif invalid")
            );
        return nilaiTarif;
    }

    private TarifType LoadTarif(ITarifKey tarifKey)
    {
        var tarif = _tarifRepo.LoadEntity(tarifKey)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Tarif invalid")
            );
        return tarif;
    }

    private JaminanType LoadJaminan(IJaminanKey jaminan)
    {
        var jmn = _jaminanRepo.LoadEntity(jaminan)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Jaminan invalid")
            );
        return jmn;
    }

    private IEnumerable<KomponenType> ListKomponenTarif(IEnumerable<IKomponenKey> listKey)
    {
        var result = _komponenRepo
            .ListData(listKey)?.ToList() ?? [];
        return result;
    }
    private PpaType LoadPpa(IPpaKey key)
    {
        var ppa = _ppaRepo.LoadEntity(key)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"PPA '{key.PpaId}' invalid")
            );
        return ppa;
    }
    private MapJaminanJkType LoadMapJmnJk(IJaminanKey key)
    {
        var map = _mapJaminanJkRepo.LoadEntity(key)
            .Match(
                onSome: x => x,
                onNone: () => MapJaminanJkType.Default
            );
        return map;
    }

    #endregion
}
