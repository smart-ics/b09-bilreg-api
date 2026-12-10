namespace Bilreg.Application.RadContext.RadOwareFeature;

public record RadOwareOutboundPayload(
    string OrderId,
    string OrderNo,
    string Modality,
    int Urgency,
    string ClinicalNote,
    RadOwarePatientPayload Patient,
    IReadOnlyList<RadOwareOrderItemPayload> Items);

public record RadOwarePatientPayload(
    string RegId,
    string PatientId,
    string PatientName,
    DateTime BirthDate,
    string Gender,
    int AgeAtOrder);

public record RadOwareOrderItemPayload(
    int ItemNo,
    string TarifId,
    string TarifName,
    string Modality);
