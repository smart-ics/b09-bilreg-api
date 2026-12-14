using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;

namespace Bilreg.Application.LabContext.LabResultFeature;

/// <summary>
/// Maps <see cref="LabOrderModel"/> and <see cref="LabResultDocumentModel"/> into the
/// shared <see cref="EmrLabelGenPayload"/> contract (architecture TD-03).
/// </summary>
public interface ILabEmrLabelPayloadBuilder
{
    EmrLabelGenPayload Build(LabOrderModel order, LabResultDocumentModel result);
    string BuildJson(LabOrderModel order, LabResultDocumentModel result);
    string Serialize(EmrLabelGenPayload payload);
}
