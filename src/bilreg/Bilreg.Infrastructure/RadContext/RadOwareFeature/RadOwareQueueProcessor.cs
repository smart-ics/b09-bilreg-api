using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Domain.RadContext.RadOwareFeature;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Infrastructure.RadContext.RadOwareFeature;

public class RadOwareQueueProcessor : IRadOwareQueueProcessor
{
    public const string WorkerUserId = "OWARE-WORKER";

    private readonly IRadOwareQueueDal _queueDal;
    private readonly IRadOwareClient _owareClient;
    private readonly ITglJamProvider? _tglJamProvider;

    public RadOwareQueueProcessor(
        IRadOwareQueueDal queueDal,
        IRadOwareClient owareClient,
        ITglJamProvider? tglJamProvider = null)
    {
        _queueDal = queueDal;
        _owareClient = owareClient;
        _tglJamProvider = tglJamProvider;
    }

    public RadOwareProcessItemResult ProcessOne(string queueId, string actorUserId)
    {
        var dto = _queueDal.GetData(RadOwareQueueModel.Key(queueId))
            ?? throw new KeyNotFoundException($"Queue '{queueId}' tidak ditemukan.");

        var queue = dto.ToModel();
        var sendResult = _owareClient.SendOrder(queue.PayloadJson);
        var now = _tglJamProvider?.Now ?? DateTime.Now;

        if (sendResult.Success)
            queue.MarkSent(sendResult.AccessionNo ?? string.Empty, now);
        else
            queue.MarkFailed(sendResult.ErrorMessage ?? "OWARE PACS send failed", now);

        using (var trans = TransHelper.NewScope())
        {
            _queueDal.Update(RadOwareQueueDto.FromModel(queue));
            trans.Complete();
        }

        return new RadOwareProcessItemResult(
            queue.QueueId,
            sendResult.Success,
            sendResult.Success ? queue.AccessionNo : null,
            sendResult.ErrorMessage);
    }

    public RadOwareProcessBatchResult ProcessBatch(int batchSize, string actorUserId, int maxRetryCount = 3)
    {
        var items = _queueDal.ListProcessable(batchSize, maxRetryCount).ToList();
        var succeeded = 0;
        var failed = 0;

        foreach (var item in items)
        {
            var result = ProcessOne(item.QueueId, actorUserId);
            if (result.Success)
                succeeded++;
            else
                failed++;
        }

        return new RadOwareProcessBatchResult(items.Count, succeeded, failed);
    }
}
