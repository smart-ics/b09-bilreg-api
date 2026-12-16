using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.IgdContext.TindakanIgdFeature;

namespace Bilreg.Application.IgdContext.TindakanIgdFeature;

public interface ITindakanIgdEmrLabelPayloadBuilder
{
    EmrLabelGenPayload Build(TindakanIgdModel tindakan, string labelUserName);
    string BuildJson(TindakanIgdModel tindakan, string labelUserName);
}
