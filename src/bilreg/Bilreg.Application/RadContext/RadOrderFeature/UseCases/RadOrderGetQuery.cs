using Ardalis.GuardClauses;
using Bilreg.Application.RadContext.RadJadwalFeature;
using Bilreg.Domain.RadContext.RadOrderFeature;
using MediatR;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadOrderGetQuery(string OrderId) : IRequest<RadOrderDetailResponse?>, IRadOrderKey;

public record RadOrderDetailResponse(
    RadOrderDto Header,
    IEnumerable<RadOrderItemDto> Items,
    RadJadwalDto? ActiveSchedule = null);

public class RadOrderGetHandler : IRequestHandler<RadOrderGetQuery, RadOrderDetailResponse?>
{
    private readonly IRadOrderDal _orderDal;
    private readonly IRadOrderItemDal _itemDal;
    private readonly IRadJadwalRepo? _radJadwalRepo;

    public RadOrderGetHandler(
        IRadOrderDal orderDal,
        IRadOrderItemDal itemDal,
        IRadJadwalRepo? radJadwalRepo = null)
    {
        _orderDal = orderDal;
        _itemDal = itemDal;
        _radJadwalRepo = radJadwalRepo;
    }

    public Task<RadOrderDetailResponse?> Handle(RadOrderGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));

        var header = _orderDal.GetData(request);
        if (header is null)
            return Task.FromResult<RadOrderDetailResponse?>(null);

        var items = _itemDal.ListData(request);
        var activeSchedule = _radJadwalRepo?.LoadActiveByOrderId(request.OrderId)
            .Match<RadJadwalDto?>(
                onSome: model => RadJadwalDto.FromModel(model),
                onNone: () => null);

        var response = new RadOrderDetailResponse(header, items, activeSchedule);
        return Task.FromResult<RadOrderDetailResponse?>(response);
    }
}
