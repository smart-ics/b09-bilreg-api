using Ardalis.GuardClauses;
using Bilreg.Application.RadContext.RadOrderFeature.Integration;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Domain.RadContext.RadOwareFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadOrderChargeCmd(string OrderId, string UserId) : IRequest<RadOrderChargeResponse>, IRadOrderKey;

public record RadOrderChargeResponse(bool Success, string? BillingTindakanId, string? BillingLastError);

public class RadOrderChargeHandler : IRequestHandler<RadOrderChargeCmd, RadOrderChargeResponse>
{
    private readonly IRadOrderRepo _radOrderRepo;
    private readonly IRadBillingIntegration _radBillingIntegration;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IRadOwareQueueDal? _radOwareQueueDal;
    private readonly IRadOwareClient? _radOwareClient;

    public RadOrderChargeHandler(
        IRadOrderRepo radOrderRepo,
        IRadBillingIntegration radBillingIntegration,
        ITglJamProvider tglJamProvider,
        IRadOwareQueueDal? radOwareQueueDal = null,
        IRadOwareClient? radOwareClient = null)
    {
        _radOrderRepo = radOrderRepo;
        _radBillingIntegration = radBillingIntegration;
        _tglJamProvider = tglJamProvider;
        _radOwareQueueDal = radOwareQueueDal;
        _radOwareClient = radOwareClient;
    }

    public Task<RadOrderChargeResponse> Handle(RadOrderChargeCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var order = _radOrderRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => null as RadOrderModel
            );

        if (order is null)
            throw new KeyNotFoundException($"Order radiologi '{request.OrderId}' tidak ditemukan.");

        var occurredAt = _tglJamProvider.Now;
        order.Charge(request.UserId);

        var success = false;
        try
        {
            var billingRefId = _radBillingIntegration.ChargeOrder(order, request.UserId, occurredAt);
            order.MarkCharged(billingRefId, request.UserId, occurredAt);
            success = true;
        }
        catch (RadBillingChargeException ex)
        {
            order.RecordBillingError(ex.Message, request.UserId, occurredAt);
        }

        using (var trans = TransHelper.NewScope())
        {
            _radOrderRepo.SaveChanges(order);
            trans.Complete();
        }

        if (success && _radOwareClient is { IsActive: true } && _radOwareQueueDal is not null)
        {
            try
            {
                var existing = _radOwareQueueDal.GetByOrderId(order.OrderId);
                if (existing is null)
                {
                    var payload = RadOwarePayloadBuilder.Build(order);
                    var payloadJson = RadOwarePayloadBuilder.Serialize(payload);
                    var queue = RadOwareQueueModel.CreatePending(
                        order.OrderId,
                        order.OrderNo,
                        order.Patient.PatientName,
                        order.Modality.ToString(),
                        payloadJson,
                        occurredAt);
                    using var owareTrans = TransHelper.NewScope();
                    _radOwareQueueDal.Insert(RadOwareQueueDto.FromModel(queue));
                    owareTrans.Complete();
                }
            }
            catch
            {
                // Resilient: error enqueue PACS tidak boleh menggagalkan transaksi billing.
            }
        }

        var response = new RadOrderChargeResponse(
            success,
            string.IsNullOrWhiteSpace(order.BillingTindakanId) ? null : order.BillingTindakanId,
            string.IsNullOrWhiteSpace(order.BillingLastError) ? null : order.BillingLastError);

        return Task.FromResult(response);
    }
}
