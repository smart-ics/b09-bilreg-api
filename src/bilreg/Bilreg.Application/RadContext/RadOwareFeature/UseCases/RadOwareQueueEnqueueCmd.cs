using Ardalis.GuardClauses;
using Bilreg.Application.RadContext.RadOrderFeature;
using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Domain.RadContext.RadOwareFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOwareFeature.UseCases;

public record RadOwareQueueEnqueueCmd(string OrderId, string UserId)
    : IRequest<RadOwareQueueEnqueueResponse>, IRadOrderKey;

public record RadOwareQueueEnqueueResponse(string QueueId, bool AlreadyExisted = false);

public class RadOwareQueueEnqueueHandler : IRequestHandler<RadOwareQueueEnqueueCmd, RadOwareQueueEnqueueResponse>
{
    private readonly IRadOrderRepo _radOrderRepo;
    private readonly IRadOwareQueueDal _queueDal;
    private readonly ITglJamProvider? _tglJamProvider;

    public RadOwareQueueEnqueueHandler(
        IRadOrderRepo radOrderRepo,
        IRadOwareQueueDal queueDal,
        ITglJamProvider? tglJamProvider = null)
    {
        _radOrderRepo = radOrderRepo;
        _queueDal = queueDal;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadOwareQueueEnqueueResponse> Handle(
        RadOwareQueueEnqueueCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var order = _radOrderRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => null as RadOrderModel);

        if (order is null)
            throw new KeyNotFoundException($"Order radiologi '{request.OrderId}' tidak ditemukan.");

        if (string.IsNullOrWhiteSpace(order.BillingTindakanId))
            throw new InvalidOperationException(
                $"Order '{order.OrderId}' belum memiliki BillingTindakanId; hanya order yang sudah ter-charge yang dapat di-enqueue ke PACS.");

        var existing = _queueDal.GetByOrderId(order.OrderId);
        if (existing is not null && existing.QueueStatus != (int)RadOwareQueueStatusEnum.Failed)
            return Task.FromResult(new RadOwareQueueEnqueueResponse(existing.QueueId, AlreadyExisted: true));

        var payload = RadOwarePayloadBuilder.Build(order);
        var payloadJson = RadOwarePayloadBuilder.Serialize(payload);
        var now = _tglJamProvider?.Now ?? DateTime.Now;

        var queue = RadOwareQueueModel.CreatePending(
            order.OrderId,
            order.OrderNo,
            order.Patient.PatientName,
            order.Modality.ToString(),
            payloadJson,
            now);

        using (var trans = TransHelper.NewScope())
        {
            _queueDal.Insert(RadOwareQueueDto.FromModel(queue));
            trans.Complete();
        }

        return Task.FromResult(new RadOwareQueueEnqueueResponse(queue.QueueId));
    }
}
