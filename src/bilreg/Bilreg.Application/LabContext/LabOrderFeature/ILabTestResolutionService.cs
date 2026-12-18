using Bilreg.Domain.LabContext.LabOrderFeature;

namespace Bilreg.Application.LabContext.LabOrderFeature;

public record LabPatientDemographics(
    string? Gender,
    DateTime BirthDate,
    DateTime OrderTimestamp);

public record ResolvedLabOrderLine(
    LabOrderItemModel Item,
    IReadOnlyList<LabOrderItemComponentModel> Components);

public interface ILabTestResolutionService
{
    IReadOnlyList<ResolvedLabOrderLine> ResolveByTarifItems(IEnumerable<LabOrderTarifItemInput> items);

    IReadOnlyList<ResolvedLabOrderLine> ResolveByTarifItems(
        IEnumerable<LabOrderTarifItemInput> items,
        LabPatientDemographics demographics);
}
