using Ardalis.GuardClauses;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadEquipmentUpdateCmd(
    string EquipmentId,
    string EquipmentName,
    string Modality,
    string RoomId,
    string RoomName,
    bool IsActive,
    string OperationalStatus,
    bool SupportsContrast,
    string UserId = "") : IRequest<RadEquipmentDto>;

public class RadEquipmentUpdateHandler : IRequestHandler<RadEquipmentUpdateCmd, RadEquipmentDto>
{
    private readonly IRadEquipmentDal _equipmentDal;
    private readonly ITglJamProvider _tglJamProvider;

    public RadEquipmentUpdateHandler(IRadEquipmentDal equipmentDal, ITglJamProvider tglJamProvider)
    {
        _equipmentDal = equipmentDal;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadEquipmentDto> Handle(RadEquipmentUpdateCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.EquipmentId, nameof(request.EquipmentId));
        Guard.Against.NullOrWhiteSpace(request.EquipmentName, nameof(request.EquipmentName));
        Guard.Against.NullOrWhiteSpace(request.Modality, nameof(request.Modality));

        var equipmentId = request.EquipmentId.Trim();
        var existing = _equipmentDal.GetData(equipmentId);
        if (existing is null)
            throw new KeyNotFoundException($"Mesin radiologi '{equipmentId}' tidak ditemukan.");

        var normalizedStatus = RadEquipmentCommandSupport.NormalizeOperationalStatus(request.OperationalStatus);
        var now = _tglJamProvider.Now;
        var user = request.UserId?.Trim() ?? string.Empty;

        var updated = existing with
        {
            EquipmentName = request.EquipmentName.Trim(),
            Modality = request.Modality.Trim(),
            RoomId = request.RoomId?.Trim() ?? string.Empty,
            RoomName = request.RoomName?.Trim() ?? string.Empty,
            IsActive = request.IsActive,
            OperationalStatus = normalizedStatus,
            SupportsContrast = request.SupportsContrast,
            UpdUser = user,
            UpdDate = now
        };

        _equipmentDal.Update(updated);
        return Task.FromResult(updated);
    }
}
