namespace Bilreg.Application.RadContext.RadJadwalFeature;

public record RadEquipmentDto(
    string EquipmentId,
    string EquipmentName,
    string Modality,
    string RoomId,
    string RoomName,
    bool IsActive,
    string OperationalStatus = "Active",
    bool SupportsContrast = false,
    string CrtUser = "",
    DateTime? CrtDate = null,
    string UpdUser = "",
    DateTime? UpdDate = null)
{
    public RadEquipmentDto() : this(
        string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, true,
        "Active", false, string.Empty, null, string.Empty, null)
    {
    }
}
