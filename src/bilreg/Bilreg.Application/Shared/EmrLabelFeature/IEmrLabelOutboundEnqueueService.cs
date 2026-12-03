namespace Bilreg.Application.Shared.EmrLabelFeature;

public interface IEmrLabelOutboundEnqueueService
{
    string EnqueueOrUpdate(
        string regId,
        string reffId,
        string labelTypeId,
        string sourceContext,
        string payloadJson,
        string? targetEndpoint = null,
        DateTime createdAt = default);
}
