using Bilreg.Domain.ApotekContext.QueueFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.ApotekContext.QueueFeature;

/// <summary>
/// Kontrak repository untuk entitas workstation antrean farmasi (BILRG_AptWorkstation).
/// </summary>
public interface IPharmacyWorkstationRepo :
    ISaveChange<PharmacyWorkstationModel>,
    IDeleteEntity<IPharmacyWorkstationKey>,
    ILoadEntity<PharmacyWorkstationModel, IPharmacyWorkstationKey>
{
    IReadOnlyList<PharmacyWorkstationModel> ListData(
        string? layananId = null,
        WorkstationTypeEnum? workstationType = null,
        bool activeOnly = false);

    bool HasActiveCall(string workstationId);
}
