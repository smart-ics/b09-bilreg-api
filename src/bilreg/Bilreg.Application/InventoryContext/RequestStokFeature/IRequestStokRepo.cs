using System.Data;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.InventoryContext.RequestStokFeature;

public interface IRequestStokRepo :
    ISaveChange<RequestStokModel>,
    ILoadEntity<RequestStokModel, IRequestStokKey>
{
    void SaveChanges(RequestStokModel model, IDbConnection conn, IDbTransaction trans);
    MayBe<RequestStokModel> LoadEntity(IRequestStokKey key, IDbConnection conn, IDbTransaction trans);
    MayBe<RequestStokModel> LoadEntityForUpdate(IRequestStokKey key, IDbConnection conn, IDbTransaction trans);
    MayBe<RequestStokModel> LoadByLayananBrg(string layananId, string brgId);
    MayBe<RequestStokModel> LoadByLayananBrgForUpdate(string layananId, string brgId, IDbConnection conn, IDbTransaction trans);
    IEnumerable<RequestStokModel> ListByLayanan(string layananId, bool openOnly = true);
    IEnumerable<RequestStokModel> ListOpen();
    IReadOnlyDictionary<(string LayananId, string BrgId), RequestStokInFlightSummary> ListInFlightSummary(
        IEnumerable<(string LayananId, string BrgId)> keys);
    RequestStokInFlightBlocker ListInFlightBlockers(
        string layananId, string brgId, IDbConnection conn, IDbTransaction trans);
}

public record RequestStokInFlightSummary(
    string LayananId,
    string BrgId,
    decimal InTransitQty,
    decimal ActiveOrderQty);

public record RequestStokInFlightBlocker(
    IReadOnlyList<string> InTransitMutasiBrgIds,
    IReadOnlyList<string> ActiveOrderMutasiIds)
{
    public bool HasAny => InTransitMutasiBrgIds.Count > 0 || ActiveOrderMutasiIds.Count > 0;
}
