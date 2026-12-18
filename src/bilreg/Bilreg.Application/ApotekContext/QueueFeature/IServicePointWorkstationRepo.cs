using Bilreg.Domain.ApotekContext.QueueFeature;

namespace Bilreg.Application.ApotekContext.QueueFeature;

/// <summary>
/// Kontrak repository untuk pemetaan many-to-many ServicePoint dan Workstation (BILRG_AptServicePointWorkstation).
/// </summary>
public interface IServicePointWorkstationRepo
{
    IReadOnlyList<ServicePointWorkstationModel> ListByWorkstation(string workstationId);
    IReadOnlyList<ServicePointWorkstationModel> ListByServicePoint(string servicePointId);
    void ReplaceByWorkstation(string workstationId, IReadOnlyList<ServicePointWorkstationModel> items);
}
