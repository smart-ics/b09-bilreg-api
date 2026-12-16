using System.Data;
using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;
using Nuna.Lib.AutoNumberHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgCreateDraftItem(
    string BrgId,
    string BatchNo = "",
    string ExpiredDate = "",
    decimal QtyKirim = 0,
    string SatuanId = ""
);

public record MutasiBrgCreateDraftCommand(
    string LayananAsalId,
    string LayananTujuanId,
    string OrderMutasiId = "",
    string DispatchNote = "",
    string UserId = "",
    string MutasiBrgId = "",
    IReadOnlyList<MutasiBrgCreateDraftItem>? Items = null
) : IRequest<MutasiBrgCreateDraftResponse>;

public record MutasiBrgCreateDraftResponse(string MutasiBrgId) : IMutasiBrgKey;

public class MutasiBrgCreateDraftHandler : IRequestHandler<MutasiBrgCreateDraftCommand, MutasiBrgCreateDraftResponse>
{
    private readonly ILayananRepo _layananRepo;
    private readonly IOrderMutasiRepo _orderMutasiRepo;
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly ITglJamProvider? _tglJamProvider;
    private readonly IBrgRepo? _brgRepo;
    private readonly ISatuanRepo? _satuanRepo;
    private readonly ISqlDatabase? _sqlDatabase;
    private readonly ILegacyStockReadPort? _legacyStockReadPort;

    public MutasiBrgCreateDraftHandler(
        ILayananRepo layananRepo,
        IOrderMutasiRepo orderMutasiRepo,
        IMutasiBrgRepo mutasiBrgRepo,
        ITglJamProvider? tglJamProvider = null,
        IBrgRepo? brgRepo = null,
        ISatuanRepo? satuanRepo = null,
        ISqlDatabase? sqlDatabase = null,
        ILegacyStockReadPort? legacyStockReadPort = null)
    {
        _layananRepo = layananRepo;
        _orderMutasiRepo = orderMutasiRepo;
        _mutasiBrgRepo = mutasiBrgRepo;
        _tglJamProvider = tglJamProvider;
        _brgRepo = brgRepo;
        _satuanRepo = satuanRepo;
        _sqlDatabase = sqlDatabase;
        _legacyStockReadPort = legacyStockReadPort;
    }

    public Task<MutasiBrgCreateDraftResponse> Handle(MutasiBrgCreateDraftCommand request, CancellationToken cancellationToken)
    {
        // 1. Guard input
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.LayananAsalId, nameof(request.LayananAsalId));
        Guard.Against.NullOrWhiteSpace(request.LayananTujuanId, nameof(request.LayananTujuanId));

        if (request.LayananAsalId.Trim().Equals(request.LayananTujuanId.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Unit asal dan tujuan tidak boleh sama");

        // 2. Validate LayananAsal and LayananTujuan existence
        var asalMaybe = _layananRepo.LoadEntity(LayananType.Key(request.LayananAsalId));
        if (!asalMaybe.HasValue)
            throw new KeyNotFoundException($"LayananAsalId '{request.LayananAsalId}' not found");
        var asal = asalMaybe.Value;

        var tujuanMaybe = _layananRepo.LoadEntity(LayananType.Key(request.LayananTujuanId));
        if (!tujuanMaybe.HasValue)
            throw new KeyNotFoundException($"LayananTujuanId '{request.LayananTujuanId}' not found");
        var tujuan = tujuanMaybe.Value;

        // 3. Persist draft (create new or update existing) atomically with OrderMutasi row-lock
        var orderMutasiId = request.OrderMutasiId?.Trim() ?? string.Empty;
        MutasiBrgModel? savedModel = null;
        if (_sqlDatabase is not null)
        {
            _sqlDatabase.ExecuteTransaction((conn, trans) =>
            {
                savedModel = ExecuteSaveDraft(request, asal, tujuan, orderMutasiId, conn, trans, useTransaction: true);
            });
        }
        else
        {
            savedModel = ExecuteSaveDraft(request, asal, tujuan, orderMutasiId, null, null, useTransaction: false);
        }

        return Task.FromResult(new MutasiBrgCreateDraftResponse(savedModel!.MutasiBrgId));
    }

    private MutasiBrgModel ExecuteSaveDraft(
        MutasiBrgCreateDraftCommand request,
        LayananType asal,
        LayananType tujuan,
        string orderMutasiId,
        IDbConnection? conn,
        IDbTransaction? trans,
        bool useTransaction)
    {
        var mutasiBrgId = request.MutasiBrgId?.Trim() ?? string.Empty;

        // Lock and validate OrderMutasi inside atomic block if provided
        if (!string.IsNullOrWhiteSpace(orderMutasiId) && orderMutasiId != "-")
        {
            var orderKey = OrderMutasiModel.Key(orderMutasiId);
            var orderMaybe = useTransaction
                ? _orderMutasiRepo.LoadEntityForUpdate(orderKey, conn!, trans!)
                : _orderMutasiRepo.LoadEntity(orderKey);

            if (!orderMaybe.HasValue)
                throw new KeyNotFoundException($"OrderMutasi '{orderMutasiId}' not found");

            var order = orderMaybe.Value;
            if (order.State is not (OrderMutasiStateEnum.Approved or OrderMutasiStateEnum.PartiallyFulfilled))
                throw new InvalidOperationException($"OrderMutasi '{orderMutasiId}' is not in Approved or PartiallyFulfilled state (Current: {order.State})");

            if (!string.IsNullOrWhiteSpace(order.LayananTujuan.LayananId) && order.LayananTujuan.LayananId != "-"
                && !order.LayananTujuan.LayananId.Equals(request.LayananAsalId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"LayananAsal '{request.LayananAsalId}' does not match OrderMutasi destination '{order.LayananTujuan.LayananId}'");
            }

            if (!string.IsNullOrWhiteSpace(order.LayananOrder.LayananId) && order.LayananOrder.LayananId != "-"
                && !order.LayananOrder.LayananId.Equals(request.LayananTujuanId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"LayananTujuan '{request.LayananTujuanId}' does not match OrderMutasi requester '{order.LayananOrder.LayananId}'");
            }

            if (string.IsNullOrWhiteSpace(mutasiBrgId))
            {
                var existingDraftId = useTransaction
                    ? _mutasiBrgRepo.FindActiveDraftIdByOrderMutasi(orderMutasiId, conn, trans)
                    : _mutasiBrgRepo.FindActiveDraftIdByOrderMutasi(orderMutasiId);

                if (!string.IsNullOrWhiteSpace(existingDraftId))
                    throw new InvalidOperationException(
                        $"OrderMutasi '{orderMutasiId}' sudah memiliki draf mutasi aktif '{existingDraftId}'. Lanjutkan draf tersebut sebelum membuat draf baru.");
            }
        }

        var validatedItems = request.Items is { Count: > 0 }
            ? ValidateAndCreateItems(request.Items, asal.LayananId)
            : [];

        if (_legacyStockReadPort is not null && validatedItems.Count > 0)
        {
            MutasiBrgBatchValidationHelper.ValidateBatchAvailability(
                _legacyStockReadPort,
                asal.LayananId,
                validatedItems.Select(x => (x.Brg.BrgId, x.BatchNo, x.ExpiredDate, x.QtyKirim)));
        }

        MutasiBrgModel model;

        if (!string.IsNullOrWhiteSpace(mutasiBrgId))
        {
            var key = MutasiBrgModel.Key(mutasiBrgId);
            var existingMaybe = useTransaction
                ? _mutasiBrgRepo.LoadEntityForUpdate(key, conn!, trans!)
                : _mutasiBrgRepo.LoadEntity(key);

            if (!existingMaybe.HasValue)
                throw new KeyNotFoundException($"MutasiBrg with Id '{mutasiBrgId}' not found");

            model = existingMaybe.Value;
            if (model.State != MutasiBrgStateEnum.Draft)
                throw new InvalidOperationException($"MutasiBrg '{mutasiBrgId}' is not in Draft state (Current: {model.State})");

            model.UpdateDispatchNote(request.DispatchNote ?? string.Empty);
            model.SetOrderMutasiId(orderMutasiId);

            if (request.Items is not null)
                model.ReplaceItems(validatedItems);
        }
        else
        {
            var newId = NunaId.NewLegacy("MT", 'A');
            var now = _tglJamProvider?.Now ?? DateTime.Now;
            model = MutasiBrgModel.Create(
                id: newId,
                date: now,
                asal: asal.ToReff(),
                tujuan: tujuan.ToReff(),
                orderMutasiId: orderMutasiId,
                dispatchNote: request.DispatchNote ?? string.Empty,
                userId: request.UserId ?? string.Empty);

            foreach (var item in validatedItems)
                model.AddItem(item);
        }

        if (useTransaction)
            _mutasiBrgRepo.SaveChanges(model, conn!, trans!);
        else
            _mutasiBrgRepo.SaveChanges(model);

        return model;
    }

    private List<MutasiBrgItemModel> ValidateAndCreateItems(IReadOnlyList<MutasiBrgCreateDraftItem> items, string layananAsalId)
    {
        if (_brgRepo is null || _satuanRepo is null)
            throw new InvalidOperationException("IBrgRepo and ISatuanRepo are required when Items are provided.");

        var result = new List<MutasiBrgItemModel>(items.Count);

        foreach (var item in items)
        {
            Guard.Against.Null(item, nameof(items));
            Guard.Against.NullOrWhiteSpace(item.BrgId, nameof(item.BrgId));
            Guard.Against.NullOrWhiteSpace(item.SatuanId, nameof(item.SatuanId));

            if (item.QtyKirim <= 0)
                throw new ArgumentException("QtyKirim harus lebih dari 0", nameof(item.QtyKirim));

            var brgMaybe = _brgRepo.LoadEntity(BarangModel.Key(item.BrgId));
            if (!brgMaybe.HasValue)
                throw new KeyNotFoundException($"BrgId '{item.BrgId}' not found");

            var brg = brgMaybe.Value;
            if (!brg.IsAktif)
                throw new InvalidOperationException($"Barang '{brg.BrgName}' ({brg.BrgId}) berstatus Non-Aktif.");

            var satuanMaybe = _satuanRepo.LoadEntity(SatuanType.Key(item.SatuanId));
            if (!satuanMaybe.HasValue)
                throw new KeyNotFoundException($"SatuanId '{item.SatuanId}' not found");

            var satuan = satuanMaybe.Value;

            var groupRekDkId = brg.GroupRekDk?.GroupRekDkId ?? string.Empty;
            var normalizedExpiredDate = MutasiBrgBatchValidationHelper.ValidateAndNormalizePharmacyExpiredDate(
                brg.BrgId,
                groupRekDkId,
                layananAsalId,
                item.BatchNo ?? string.Empty,
                item.ExpiredDate,
                _legacyStockReadPort);

            result.Add(MutasiBrgItemModel.Create(
                brg: brg.ToReff(),
                batchNo: item.BatchNo ?? string.Empty,
                expiredDate: normalizedExpiredDate,
                qtyKirim: item.QtyKirim,
                satuan: satuan));
        }

        return result;
    }
}
