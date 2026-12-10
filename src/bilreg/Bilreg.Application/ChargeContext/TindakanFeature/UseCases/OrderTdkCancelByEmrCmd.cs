using Ardalis.GuardClauses;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

public record OrderTdkCancelByEmrCmd(
    string ChartOrderId,
    string ReffId,
    string UserId) : IRequest<OrderTdkCancelByEmrResponse>;

public record OrderTdkCancelByEmrResponse(
    int CancelledCount,
    int UnchangedCount,
    IEnumerable<string> CancelledOrderTdkIds);

public class OrderTdkCancelByEmrHandler : IRequestHandler<OrderTdkCancelByEmrCmd, OrderTdkCancelByEmrResponse>
{
    private readonly IOrderTdkRepo _orderTdkRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public OrderTdkCancelByEmrHandler(
        IOrderTdkRepo orderTdkRepo,
        ITglJamProvider tglJamProvider)
    {
        _orderTdkRepo = orderTdkRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<OrderTdkCancelByEmrResponse> Handle(OrderTdkCancelByEmrCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        if (string.IsNullOrWhiteSpace(request.ChartOrderId) && string.IsNullOrWhiteSpace(request.ReffId))
            throw new ArgumentException("ChartOrderId atau ReffId harus diisi");

        var existingOrders = _orderTdkRepo.ListDataByChartOrder(request.ChartOrderId, request.ReffId)?.ToList() ?? [];
        var now = _tglJamProvider.Now;

        int cancelled = 0;
        int unchanged = 0;
        var cancelledIds = new List<string>();

        foreach (var order in existingOrders)
        {
            if (order.StatusOrder == StatusOrderEnum.Ordered)
            {
                order.Cancel(request.UserId, now);
                _orderTdkRepo.SaveChanges(order);
                cancelled++;
                cancelledIds.Add(order.OrderTdkId);
            }
            else
            {
                unchanged++;
            }
        }

        var response = new OrderTdkCancelByEmrResponse(cancelled, unchanged, cancelledIds);
        return Task.FromResult(response);
    }
}
