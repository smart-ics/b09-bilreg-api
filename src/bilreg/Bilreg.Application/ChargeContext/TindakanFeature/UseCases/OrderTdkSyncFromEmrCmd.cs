using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

public record OrderTdkSyncItemInput(
    int NoUrut,
    string TarifId,
    string? TarifName,
    int Qty,
    string Keterangan);

public record OrderTdkSyncFromEmrCmd(
    string ChartId,
    string ChartOrderId,
    string ReffId,
    string RegId,
    string LayananId,
    string DokterId,
    string UserId,
    string Description,
    IEnumerable<OrderTdkSyncItemInput> Items) : IRequest<OrderTdkSyncFromEmrResponse>;

public record OrderTdkSyncFromEmrResponse(
    int InsertedCount,
    int UpdatedCount,
    int CancelledCount,
    int UnchangedCount,
    IEnumerable<string> ActiveOrderTdkIds);

public class OrderTdkSyncFromEmrHandler : IRequestHandler<OrderTdkSyncFromEmrCmd, OrderTdkSyncFromEmrResponse>
{
    private readonly IRegRepo _regRepo;
    private readonly ILayananRepo _layananRepo;
    private readonly IPpaRepo _ppaRepo;
    private readonly ITarifRepo _tarifRepo;
    private readonly IOrderTdkRepo _orderTdkRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public OrderTdkSyncFromEmrHandler(
        IRegRepo regRepo,
        ILayananRepo layananRepo,
        IPpaRepo ppaRepo,
        ITarifRepo tarifRepo,
        IOrderTdkRepo orderTdkRepo,
        ITglJamProvider tglJamProvider)
    {
        _regRepo = regRepo;
        _layananRepo = layananRepo;
        _ppaRepo = ppaRepo;
        _tarifRepo = tarifRepo;
        _orderTdkRepo = orderTdkRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<OrderTdkSyncFromEmrResponse> Handle(OrderTdkSyncFromEmrCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));
        Guard.Against.NullOrWhiteSpace(request.ChartOrderId, nameof(request.ChartOrderId));
        Guard.Against.NullOrWhiteSpace(request.ReffId, nameof(request.ReffId));

        var reg = _regRepo.LoadEntity(RegModel.Key(request.RegId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Register {request.RegId} not found")
            );

        if (!reg.IsAktif)
            throw new ArgumentException($"Register '{request.RegId}' tidak aktif");

        var layananId = !string.IsNullOrWhiteSpace(request.LayananId)
            ? request.LayananId
            : reg.Layanan.LayananId;
        var layanan = _layananRepo.LoadEntity(LayananType.Key(layananId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Layanan {layananId} not found")
            );

        var dokterId = !string.IsNullOrWhiteSpace(request.DokterId)
            ? request.DokterId
            : reg.Dokter.PpaId;
        var dokter = _ppaRepo.LoadEntity(PpaType.Key(dokterId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Dokter {dokterId} not found")
            );

        var existingOrders = _orderTdkRepo.ListDataByChartOrder(request.ChartOrderId, request.ReffId)?.ToList() ?? [];
        var incomingItems = request.Items?.ToList() ?? [];
        var now = _tglJamProvider.Now;

        int inserted = 0;
        int updated = 0;
        int cancelled = 0;
        int unchanged = 0;
        var activeIds = new List<string>();

        // 1. Process incoming items (Insert new or Update matching Ordered)
        var matchedExistingIds = new HashSet<string>();

        foreach (var incoming in incomingItems)
        {
            var match = existingOrders.FirstOrDefault(x =>
                !matchedExistingIds.Contains(x.OrderTdkId) &&
                x.StatusOrder is StatusOrderEnum.Ordered or StatusOrderEnum.Executed &&
                IsSameTarif(x.Tarif.TarifId, incoming.TarifId));

            if (match is not null)
            {
                matchedExistingIds.Add(match.OrderTdkId);

                if (match.StatusOrder == StatusOrderEnum.Executed)
                {
                    // Executed items are preserved as-is
                    unchanged++;
                    activeIds.Add(match.OrderTdkId);
                }
                else if (match.StatusOrder == StatusOrderEnum.Ordered)
                {
                    match.UpdateFromEmr(incoming.Qty, incoming.Keterangan, request.UserId, now);
                    _orderTdkRepo.SaveChanges(match);
                    updated++;
                    activeIds.Add(match.OrderTdkId);
                }
            }
            else
            {
                // New item
                TarifType tarif = null;
                if (!string.IsNullOrWhiteSpace(incoming.TarifId))
                {
                    tarif = _tarifRepo.LoadEntity(TarifType.Key(incoming.TarifId)).GetValueOrDefault();
                }

                tarif ??= TarifType.Default;

                var freeText = !string.IsNullOrWhiteSpace(incoming.Keterangan)
                    ? incoming.Keterangan
                    : (!string.IsNullOrWhiteSpace(incoming.TarifName) ? incoming.TarifName : "-");

                var newOrder = OrderTdkModel.CreateFromEmr(
                    reg,
                    dokter,
                    layanan,
                    tarif,
                    incoming.Qty,
                    freeText,
                    request.ChartId,
                    request.ChartOrderId,
                    request.ReffId,
                    incoming.NoUrut,
                    request.UserId,
                    now);

                _orderTdkRepo.SaveChanges(newOrder);
                inserted++;
                activeIds.Add(newOrder.OrderTdkId);
            }
        }

        // 2. Process existing items not in incoming list
        foreach (var existing in existingOrders)
        {
            if (matchedExistingIds.Contains(existing.OrderTdkId))
                continue;

            if (existing.StatusOrder == StatusOrderEnum.Executed)
            {
                // Preserved as-is
                unchanged++;
                activeIds.Add(existing.OrderTdkId);
            }
            else if (existing.StatusOrder == StatusOrderEnum.Ordered)
            {
                // Cancelled
                existing.Cancel(request.UserId, now);
                _orderTdkRepo.SaveChanges(existing);
                cancelled++;
            }
        }

        var response = new OrderTdkSyncFromEmrResponse(inserted, updated, cancelled, unchanged, activeIds);
        return Task.FromResult(response);
    }

    private static bool IsSameTarif(string? leftTarifId, string? rightTarifId)
    {
        var left = leftTarifId?.Trim();
        var right = rightTarifId?.Trim();
        return !string.IsNullOrEmpty(left) &&
               !string.IsNullOrEmpty(right) &&
               string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}
