using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadEquipmentDeleteCmd(string EquipmentId, string UserId = "") : IRequest<Unit>;

public class RadEquipmentInUseException : InvalidOperationException
{
    public const string Code = "RAD_EQUIPMENT_IN_USE";

    public RadEquipmentInUseException(string message) : base(message)
    {
    }
}

public class RadEquipmentDeleteHandler : IRequestHandler<RadEquipmentDeleteCmd, Unit>
{
    private readonly IRadEquipmentDal _equipmentDal;

    public RadEquipmentDeleteHandler(IRadEquipmentDal equipmentDal)
    {
        _equipmentDal = equipmentDal;
    }

    public Task<Unit> Handle(RadEquipmentDeleteCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.EquipmentId, nameof(request.EquipmentId));

        var equipmentId = request.EquipmentId.Trim();
        var existing = _equipmentDal.GetData(equipmentId);
        if (existing is null)
            throw new KeyNotFoundException($"Mesin radiologi '{equipmentId}' tidak ditemukan.");

        if (_equipmentDal.IsUsedInJadwal(equipmentId))
            throw new RadEquipmentInUseException(
                $"Mesin radiologi '{equipmentId}' sudah digunakan pada transaksi jadwal (BILRG_RadJadwal) dan tidak dapat dihapus. Silakan nonaktifkan (IsActive = false) sebagai gantinya.");

        _equipmentDal.Delete(equipmentId);
        return Task.FromResult(Unit.Value);
    }
}
