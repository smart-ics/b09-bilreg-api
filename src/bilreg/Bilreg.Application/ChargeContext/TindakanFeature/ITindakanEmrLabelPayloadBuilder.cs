using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;

namespace Bilreg.Application.ChargeContext.TindakanFeature;

public interface ITindakanEmrLabelPayloadBuilder
{
    EmrLabelGenPayload Build(TindakanModel tindakan, string userId);
    string BuildJson(TindakanModel tindakan, string userId);
}
