using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadOwareFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadOwareFeature.UseCases;

public record RadOwareRetryCmd(string QueueId, string UserId)
    : IRequest<RadOwareRetryResponse>, IRadOwareQueueKey;

public record RadOwareRetryResponse(string QueueId, int QueueStatus, bool Success, string? ErrorMessage = null);

public class RadOwareRetryHandler : IRequestHandler<RadOwareRetryCmd, RadOwareRetryResponse>
{
    private readonly IRadOwareQueueDal _queueDal;
    private readonly ITglJamProvider? _tglJamProvider;

    public RadOwareRetryHandler(
        IRadOwareQueueDal queueDal,
        ITglJamProvider? tglJamProvider = null)
    {
        _queueDal = queueDal;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadOwareRetryResponse> Handle(
        RadOwareRetryCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.QueueId, nameof(request.QueueId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var dto = _queueDal.GetData(request)
            ?? throw new KeyNotFoundException($"Queue '{request.QueueId}' tidak ditemukan.");

        var queue = dto.ToModel();
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        queue.ResetForRetry(now);

        using (var trans = TransHelper.NewScope())
        {
            _queueDal.Update(RadOwareQueueDto.FromModel(queue));
            trans.Complete();
        }

        return Task.FromResult(new RadOwareRetryResponse(
            queue.QueueId,
            (int)queue.QueueStatus,
            true));
    }
}
