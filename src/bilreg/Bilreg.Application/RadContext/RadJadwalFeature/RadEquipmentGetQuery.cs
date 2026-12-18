using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadEquipmentGetQuery(string EquipmentId) : IRequest<RadEquipmentDto?>;

public class RadEquipmentGetHandler : IRequestHandler<RadEquipmentGetQuery, RadEquipmentDto?>
{
    private readonly IRadEquipmentDal _equipmentDal;

    public RadEquipmentGetHandler(IRadEquipmentDal equipmentDal)
    {
        _equipmentDal = equipmentDal;
    }

    public Task<RadEquipmentDto?> Handle(RadEquipmentGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.EquipmentId, nameof(request.EquipmentId));

        return Task.FromResult(_equipmentDal.GetData(request.EquipmentId.Trim()));
    }
}
