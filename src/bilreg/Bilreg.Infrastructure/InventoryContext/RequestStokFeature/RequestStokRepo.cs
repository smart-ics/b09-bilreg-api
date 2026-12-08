using System.Data;
using Bilreg.Application.InventoryContext.RequestStokFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.InventoryContext.RequestStokFeature;

public class RequestStokRepo : IRequestStokRepo
{
    private readonly IRequestStokDal _dal;

    public RequestStokRepo(IRequestStokDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(RequestStokModel model)
    {
        var dto = RequestStokDto.FromModel(model);
        var existing = _dal.GetData(model);
        if (existing is not null)
            _dal.Update(dto);
        else
            _dal.Insert(dto);
    }

    public void SaveChanges(RequestStokModel model, IDbConnection conn, IDbTransaction trans)
    {
        var dto = RequestStokDto.FromModel(model);
        var existing = _dal.GetData(model, conn, trans);
        if (existing is not null)
            _dal.Update(dto, conn, trans);
        else
            _dal.Insert(dto, conn, trans);
    }

    public MayBe<RequestStokModel> LoadEntity(IRequestStokKey key)
    {
        var dto = _dal.GetData(key);
        return dto is null
            ? MayBe<RequestStokModel>.None
            : MayBe.From(dto.ToModel());
    }

    public MayBe<RequestStokModel> LoadEntity(IRequestStokKey key, IDbConnection conn, IDbTransaction trans)
    {
        var dto = _dal.GetData(key, conn, trans);
        return dto is null
            ? MayBe<RequestStokModel>.None
            : MayBe.From(dto.ToModel());
    }

    public MayBe<RequestStokModel> LoadEntityForUpdate(IRequestStokKey key, IDbConnection conn, IDbTransaction trans)
    {
        var dto = _dal.GetDataForUpdate(key, conn, trans);
        return dto is null
            ? MayBe<RequestStokModel>.None
            : MayBe.From(dto.ToModel());
    }

    public MayBe<RequestStokModel> LoadByLayananBrg(string layananId, string brgId)
    {
        var dto = _dal.GetByLayananBrg(layananId, brgId);
        return dto is null
            ? MayBe<RequestStokModel>.None
            : MayBe.From(dto.ToModel());
    }

    public MayBe<RequestStokModel> LoadByLayananBrgForUpdate(
        string layananId, string brgId, IDbConnection conn, IDbTransaction trans)
    {
        var dto = _dal.GetByLayananBrgForUpdate(layananId, brgId, conn, trans);
        return dto is null
            ? MayBe<RequestStokModel>.None
            : MayBe.From(dto.ToModel());
    }

    public IEnumerable<RequestStokModel> ListByLayanan(string layananId, bool openOnly = true)
    {
        var list = _dal.ListByLayanan(layananId, openOnly) ?? [];
        return list.Select(x => x.ToModel());
    }

    public IEnumerable<RequestStokModel> ListOpen()
    {
        var list = _dal.ListOpen() ?? [];
        return list.Select(x => x.ToModel());
    }

    public IReadOnlyDictionary<(string LayananId, string BrgId), RequestStokInFlightSummary> ListInFlightSummary(
        IEnumerable<(string LayananId, string BrgId)> keys)
    {
        var keyList = (keys ?? [])
            .Where(k => !string.IsNullOrWhiteSpace(k.LayananId) && !string.IsNullOrWhiteSpace(k.BrgId))
            .Distinct()
            .ToList();

        if (keyList.Count == 0)
            return new Dictionary<(string LayananId, string BrgId), RequestStokInFlightSummary>();

        var layananIds = keyList.Select(k => k.LayananId).Distinct().ToList();
        var brgIds = keyList.Select(k => k.BrgId).Distinct().ToList();

        var inTransitMap = (_dal.ListInTransitQty(layananIds, brgIds) ?? [])
            .ToDictionary(x => (x.LayananId, x.BrgId), x => x.Qty);
        var activeOrderMap = (_dal.ListActiveOrderQty(layananIds, brgIds) ?? [])
            .ToDictionary(x => (x.LayananId, x.BrgId), x => x.Qty);

        var result = new Dictionary<(string LayananId, string BrgId), RequestStokInFlightSummary>();
        foreach (var key in keyList)
        {
            inTransitMap.TryGetValue(key, out var inTransitQty);
            activeOrderMap.TryGetValue(key, out var activeOrderQty);
            result[key] = new RequestStokInFlightSummary(
                key.LayananId,
                key.BrgId,
                inTransitQty,
                activeOrderQty);
        }

        return result;
    }

    public RequestStokInFlightBlocker ListInFlightBlockers(
        string layananId,
        string brgId,
        IDbConnection conn,
        IDbTransaction trans)
    {
        var mutasiBrgIds = (_dal.ListInTransitMutasiBrgIds(layananId, brgId, conn, trans) ?? [])
            .Distinct()
            .ToList();
        var orderMutasiIds = (_dal.ListActiveOrderMutasiIds(layananId, brgId, conn, trans) ?? [])
            .Distinct()
            .ToList();

        return new RequestStokInFlightBlocker(mutasiBrgIds, orderMutasiIds);
    }
}
