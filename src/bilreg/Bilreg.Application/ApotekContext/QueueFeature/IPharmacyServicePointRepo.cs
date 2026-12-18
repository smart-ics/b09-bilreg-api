using Bilreg.Domain.ApotekContext.QueueFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.ApotekContext.QueueFeature;

/// <summary>
/// Kontrak repository untuk entitas konfigurasi titik layanan depo farmasi (BILRG_AptServicePoint).
/// </summary>
public interface IPharmacyServicePointRepo :
    ISaveChange<PharmacyServicePointModel>,
    IDeleteEntity<IPharmacyServicePointKey>,
    ILoadEntity<PharmacyServicePointModel, IPharmacyServicePointKey>
{
    void Save(PharmacyServicePointModel model) => SaveChanges(model);

    MayBe<PharmacyServicePointModel> Get(string servicePointId)
        => LoadEntity(PharmacyServicePointModel.Key(servicePointId));

    IReadOnlyList<PharmacyServicePointModel> ListData(string layananId, bool activeOnly = false);

    IReadOnlyList<PharmacyServicePointModel> ListAll(bool activeOnly = false);

    bool IsInUse(string servicePointId);

    IReadOnlyList<PharmacyServicePointModel> ListActive()
        => ListAll(activeOnly: true);

    IReadOnlyList<PharmacyServicePointModel> ListByLayanan(string layananId)
        => ListData(layananId, activeOnly: false);
}
