using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using MediatR;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

public record OrderTdkListQuery(string RegId, string LayananId = "") :
    IRequest<IEnumerable<OrderTdkListResponse>>, IRegKey;

public record OrderTdkListResponse(
    string OrderTdkId,
    string OrderTdkDate,
    string ChartId,
    string ChartOrderId,
    string ReffId,
    int NoUrut,
    string DokterOrderId,
    string DokterOrderName,
    string LayananId,
    string LayananName,
    string TarifId,
    string TarifName,
    int Qty,
    string Keterangan,
    int StatusOrder,
    string StatusOrderName,
    string TindakanId,
    string NilaiTarifId);

public class OrderTdkListHandler : IRequestHandler<OrderTdkListQuery, IEnumerable<OrderTdkListResponse>>
{
    private readonly IOrderTdkRepo _orderTdkRepo;
    private readonly ITindakanRepo _tdkRepo;
    private readonly IRegRepo _regRepo;
    private readonly IJaminanRepo _jaminanRepo;
    private readonly INilaiTarifRepo _nilaiTarifRepo;

    public OrderTdkListHandler(
        IOrderTdkRepo orderTdkRepo,
        ITindakanRepo tdkRepo,
        IRegRepo regRepo,
        IJaminanRepo jaminanRepo,
        INilaiTarifRepo nilaiTarifRepo)
    {
        _orderTdkRepo = orderTdkRepo;
        _tdkRepo = tdkRepo;
        _regRepo = regRepo;
        _jaminanRepo = jaminanRepo;
        _nilaiTarifRepo = nilaiTarifRepo;
    }

    public Task<IEnumerable<OrderTdkListResponse>> Handle(OrderTdkListQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));

        var reg = _regRepo.LoadEntity(RegModel.Key(request.RegId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Register {request.RegId} not found")
            );

        var listOrder = _orderTdkRepo.ListData(reg)?.ToList() ?? [];
        if (!string.IsNullOrWhiteSpace(request.LayananId))
        {
            listOrder = listOrder.Where(x => x.Layanan.LayananId == request.LayananId).ToList();
        }

        var listTdk = _tdkRepo.ListData(reg)?.ToList() ?? [];

        var jaminanKey = reg.TipeJaminan.TipeJaminanId.Length >= 3
            ? reg.TipeJaminan.TipeJaminanId[..3]
            : reg.TipeJaminan.TipeJaminanId;
        var jaminan = LoadJaminan(JaminanType.Key(jaminanKey));
        var tipeTarifKey = ResolveTipeTarif(reg.JenisReg, jaminan);

        var result = new List<OrderTdkListResponse>();

        foreach (var order in listOrder)
        {
            var matchingTdk = listTdk.FirstOrDefault(x => x.OrderTdkId == order.OrderTdkId);

            var nilaiTarifId = ResolveNilaiTarifId(order.Tarif, tipeTarifKey, reg.Kelas);

            result.Add(new OrderTdkListResponse(
                OrderTdkId: order.OrderTdkId,
                OrderTdkDate: order.OrderTdkDate.ToString("yyyy-MM-dd HH:mm:ss"),
                ChartId: order.ChartId,
                ChartOrderId: order.ChartOrderId,
                ReffId: order.ReffId,
                NoUrut: order.NoUrut,
                DokterOrderId: order.DokterOrder.PpaId,
                DokterOrderName: order.DokterOrder.PpaName,
                LayananId: order.Layanan.LayananId,
                LayananName: order.Layanan.LayananName,
                TarifId: order.Tarif.TarifId,
                TarifName: !string.IsNullOrWhiteSpace(order.Tarif.TarifName) ? order.Tarif.TarifName : order.FreeTextOrder,
                Qty: order.Qty,
                Keterangan: order.FreeTextOrder,
                StatusOrder: (int)order.StatusOrder,
                StatusOrderName: order.StatusOrder.ToString(),
                TindakanId: matchingTdk?.TindakanId ?? string.Empty,
                NilaiTarifId: nilaiTarifId
            ));
        }

        return Task.FromResult(result.AsEnumerable());
    }

    private JaminanType LoadJaminan(IJaminanKey jaminan)
    {
        return _jaminanRepo.LoadEntity(jaminan)
            .Match(
                onSome: x => x,
                onNone: () => jaminan.JaminanId == "000" ? JaminanType.Umum : JaminanType.Default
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
}
