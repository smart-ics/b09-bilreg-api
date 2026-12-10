using System.ComponentModel.DataAnnotations;
using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadOrderFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadOrderUpdateCmd(
    string OrderId,
    string UserId,
    List<RadOrderItemInputDto> Items,
    int Urgency = 0,
    string ClinicalNote = "") : IRequest<RadOrderUpdateResponse>, IRadOrderKey;

public record RadOrderUpdateResponse(
    string OrderId,
    string OrderNo,
    int RadOrderStatus,
    string Modality,
    int ItemCount,
    bool IsCito);

public class RadOrderUpdateHandler : IRequestHandler<RadOrderUpdateCmd, RadOrderUpdateResponse>
{
    private readonly IRadOrderRepo _radOrderRepo;
    private readonly IRadItemResolutionService _resolutionService;
    private readonly ITglJamProvider _tglJamProvider;

    public RadOrderUpdateHandler(
        IRadOrderRepo radOrderRepo,
        IRadItemResolutionService resolutionService,
        ITglJamProvider tglJamProvider)
    {
        _radOrderRepo = radOrderRepo;
        _resolutionService = resolutionService;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadOrderUpdateResponse> Handle(RadOrderUpdateCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.NullOrEmpty(request.Items, nameof(request.Items));

        var order = _radOrderRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => null as RadOrderModel
            );

        if (order is null)
            throw new KeyNotFoundException($"Order radiologi dengan OrderId '{request.OrderId}' tidak ditemukan.");

        var resolved = _resolutionService.ResolveItems(request.Items, order.Modality.ToString());
        if (!resolved.IsValid)
            throw new ValidationException($"EX-02: {resolved.ErrorMessage}");

        var orderUrgency = Enum.IsDefined(typeof(RadUrgencyEnum), request.Urgency)
            ? (RadUrgencyEnum)request.Urgency
            : RadUrgencyEnum.Rutin;

        order.UpdateOrder(
            resolved.Items,
            orderUrgency,
            request.ClinicalNote,
            request.UserId,
            _tglJamProvider.Now);

        _radOrderRepo.SaveChanges(order);

        return Task.FromResult(new RadOrderUpdateResponse(
            order.OrderId,
            order.OrderNo,
            (int)order.RadOrderStatus,
            order.Modality.ToString(),
            order.Items.Count,
            order.IsCito));
    }
}
