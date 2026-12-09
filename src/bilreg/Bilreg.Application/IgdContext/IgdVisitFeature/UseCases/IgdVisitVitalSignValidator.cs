using Ardalis.GuardClauses;
using Bilreg.Domain.IgdContext.IgdVisitFeature;

namespace Bilreg.Application.IgdContext.IgdVisitFeature.UseCases;

/// <summary>
/// Shared OQ-002 guard validation for optional/partial vital sign (TTV) inputs
/// used by <see cref="IgdVisitAssessTriageHandler"/> and <see cref="IgdVisitReAssessTriageHandler"/>.
/// </summary>
internal static class IgdVisitVitalSignValidator
{
    public static IgdVisitVitalSignType ValidateAndCreate(
        int? sistole,
        int? diastole,
        int? heartRate,
        int? respiratoryRate,
        int? spo2,
        decimal? bodyTemp)
    {
        if (sistole.HasValue)
            Guard.Against.OutOfRange(sistole.Value, "Sistole", 0, 300);

        if (diastole.HasValue)
            Guard.Against.OutOfRange(diastole.Value, "Diastole", 0, 250);

        if (heartRate.HasValue)
            Guard.Against.OutOfRange(heartRate.Value, "HeartRate", 0, 300);

        if (respiratoryRate.HasValue)
            Guard.Against.OutOfRange(respiratoryRate.Value, "RespiratoryRate", 0, 100);

        if (spo2.HasValue)
            Guard.Against.OutOfRange(spo2.Value, "Spo2", 0, 100);

        if (bodyTemp.HasValue)
            Guard.Against.OutOfRange(bodyTemp.Value, "BodyTemp", 25.0m, 45.0m);

        if (sistole is > 0 && diastole is > 0 && diastole.Value >= sistole.Value)
            throw new ArgumentException("Nilai Diastole harus lebih kecil dari Sistole.", "Diastole");

        return new IgdVisitVitalSignType(
            Sistole: sistole,
            Diastole: diastole,
            HeartRate: heartRate,
            RespiratoryRate: respiratoryRate,
            Spo2: spo2,
            BodyTemp: bodyTemp);
    }
}
