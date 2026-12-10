using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.Shared.Helpers;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record OrderMutasiApprovedListQuery(
    string TglYmd1,
    string TglYmd2,
    string? LayananTujuanId = null)
    : IRequest<IEnumerable<OrderMutasiApprovedListResponse>>;

public record OrderMutasiApprovedListResponse(
    string OrderMutasiId,
    string OrderMutasiDate,
    string State,
    string Priority,
    LayananReff LayananOrder,
    LayananReff LayananTujuan,
    string OrderNote,
    string? ActiveDraftMutasiBrgId = null);

public class OrderMutasiApprovedListHandler
    : IRequestHandler<OrderMutasiApprovedListQuery, IEnumerable<OrderMutasiApprovedListResponse>>
{
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly IMutasiBrgRepo? _mutasiBrgRepo;

    public OrderMutasiApprovedListHandler(
        IOrderMutasiRepo orderMutasiRepo,
        IMutasiBrgRepo? mutasiBrgRepo = null)
    {
        _orderMutasiRepo = orderMutasiRepo;
        _mutasiBrgRepo = mutasiBrgRepo;
    }

    public Task<IEnumerable<OrderMutasiApprovedListResponse>> Handle(OrderMutasiApprovedListQuery request, 
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.InvalidDateFormat(request.TglYmd1, nameof(request.TglYmd1));
        Guard.Against.InvalidDateFormat(request.TglYmd2, nameof(request.TglYmd2));

        var listApproved = ListApproved(request);
        var activeDraftMap = listApproved.Count > 0 && _mutasiBrgRepo is not null
            ? _mutasiBrgRepo.ListActiveDraftIdsByOrderMutasiIds(listApproved.Select(x => x.OrderMutasiId))
            : null;

        return Task.FromResult(GenResponse(listApproved, activeDraftMap));
    }

    private static IEnumerable<OrderMutasiApprovedListResponse> GenResponse(
        List<OrderMutasiHeaderView> listApproved,
        IReadOnlyDictionary<string, string>? activeDraftMap)
    {
        var result = listApproved
            .Select(x =>
            {
                string? activeDraftId = null;
                if (activeDraftMap is not null && activeDraftMap.TryGetValue(x.OrderMutasiId, out var foundDraftId))
                    activeDraftId = foundDraftId;

                return new OrderMutasiApprovedListResponse(
                    x.OrderMutasiId,
                    x.OrderMutasiDate.ToString("yyyy-MM-dd HH:mm:ss"),
                    x.State.ToString(),
                    x.Priority.ToString(),
                    x.LayananOrder,
                    x.LayananTujuan,
                    x.OrderNote,
                    activeDraftId);
            });
        return result;
    }

    private List<OrderMutasiHeaderView> ListApproved(OrderMutasiApprovedListQuery request)
    {
        var tgl1 = request.TglYmd1.ToDate("yyyy-MM-dd");
        var tgl2 = request.TglYmd2.ToDate("yyyy-MM-dd");
        var periode = new Periode(tgl1, tgl2);
        var listOrder = string.IsNullOrWhiteSpace(request.LayananTujuanId)
            ? _orderMutasiRepo.ListApprovedState(periode)?.ToList() ?? []
            : _orderMutasiRepo.ListApprovedState(periode, request.LayananTujuanId.Trim())?.ToList() ?? [];

        return listOrder;
    }
}
