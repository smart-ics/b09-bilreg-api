using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;

namespace Bilreg.Application.LabContext.LabResultFeature;

/// <summary>
/// Maps <see cref="LabOrderModel"/> and <see cref="LabResultDocumentModel"/> into the
/// cross-discipline <see cref="LabEmrLabelSyncPayload"/> contract (architecture TD-03).
/// </summary>
public interface ILabEmrLabelPayloadBuilder
{
    LabEmrLabelSyncPayload Build(LabOrderModel order, LabResultDocumentModel result);
    string Serialize(LabEmrLabelSyncPayload payload);
}
