using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadJadwalFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadEquipmentCreateCmd(
    string EquipmentId,
    string EquipmentName,
    string Modality,
    string RoomId,
    string RoomName,
    bool IsActive = true,
    string OperationalStatus = "Active",
    bool SupportsContrast = false,
    string UserId = "") : IRequest<RadEquipmentDto>;

public class RadEquipmentCreateHandler : IRequestHandler<RadEquipmentCreateCmd, RadEquipmentDto>
{
    private readonly IRadEquipmentDal _equipmentDal;
    private readonly ITglJamProvider _tglJamProvider;

    public RadEquipmentCreateHandler(IRadEquipmentDal equipmentDal, ITglJamProvider tglJamProvider)
    {
        _equipmentDal = equipmentDal;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadEquipmentDto> Handle(RadEquipmentCreateCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.EquipmentId, nameof(request.EquipmentId));
        Guard.Against.NullOrWhiteSpace(request.EquipmentName, nameof(request.EquipmentName));
        Guard.Against.NullOrWhiteSpace(request.Modality, nameof(request.Modality));

        var equipmentId = request.EquipmentId.Trim();
        var existing = _equipmentDal.GetData(equipmentId);
        if (existing is not null)
            throw new InvalidOperationException($"Mesin radiologi '{equipmentId}' sudah terdaftar.");

        var normalizedStatus = RadEquipmentCommandSupport.NormalizeOperationalStatus(request.OperationalStatus);
        var now = _tglJamProvider.Now;
        var user = request.UserId?.Trim() ?? string.Empty;

        var dto = new RadEquipmentDto(
            EquipmentId: equipmentId,
            EquipmentName: request.EquipmentName.Trim(),
            Modality: request.Modality.Trim(),
            RoomId: request.RoomId?.Trim() ?? string.Empty,
            RoomName: request.RoomName?.Trim() ?? string.Empty,
            IsActive: request.IsActive,
            OperationalStatus: normalizedStatus,
            SupportsContrast: request.SupportsContrast,
            CrtUser: user,
            CrtDate: now,
            UpdUser: user,
            UpdDate: now);

        _equipmentDal.Insert(dto);
        return Task.FromResult(dto);
    }
}

internal static class RadEquipmentCommandSupport
{
    public static string NormalizeOperationalStatus(string? operationalStatus)
    {
        var candidate = string.IsNullOrWhiteSpace(operationalStatus)
            ? nameof(RadEquipmentOperationalStatusEnum.Active)
            : operationalStatus.Trim();

        if (!Enum.TryParse<RadEquipmentOperationalStatusEnum>(candidate, ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed))
        {
            throw new ArgumentException(
                $"OperationalStatus '{operationalStatus}' tidak valid. Nilai yang diizinkan: Active, Maintenance, Calibration, Breakdown.",
                nameof(operationalStatus));
        }

        return parsed.ToString();
    }
}
