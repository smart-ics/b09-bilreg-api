using System.Data;
using Ardalis.GuardClauses;
using Bilreg.Application.BrgContext.BrgFeature;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgAddItemCommand(
    string MutasiBrgId,
    string BrgId,
    string BatchNo,
    string ExpiredDate,
    decimal QtyKirim,
    string SatuanId,
    string UserId = ""
) : IRequest, IMutasiBrgKey, IBrgKey, ISatuanKey;

public class MutasiBrgAddItemHandler : IRequestHandler<MutasiBrgAddItemCommand>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly IBrgRepo _brgRepo;
    private readonly ISatuanRepo _satuanRepo;
    private readonly ISqlDatabase? _sqlDatabase;
    private readonly ILegacyStockReadPort? _legacyStockReadPort;

    public MutasiBrgAddItemHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        IBrgRepo brgRepo,
        ISatuanRepo satuanRepo,
        ISqlDatabase? sqlDatabase = null,
        ILegacyStockReadPort? legacyStockReadPort = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _brgRepo = brgRepo;
        _satuanRepo = satuanRepo;
        _sqlDatabase = sqlDatabase;
        _legacyStockReadPort = legacyStockReadPort;
    }

    public Task Handle(MutasiBrgAddItemCommand request, CancellationToken cancellationToken)
    {
        // 1. Guard input
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.MutasiBrgId, nameof(request.MutasiBrgId));
        Guard.Against.NullOrWhiteSpace(request.BrgId, nameof(request.BrgId));
        Guard.Against.NullOrWhiteSpace(request.SatuanId, nameof(request.SatuanId));

        if (request.QtyKirim <= 0)
            throw new ArgumentException("QtyKirim harus lebih dari 0", nameof(request.QtyKirim));

        if (_sqlDatabase is not null)
        {
            _sqlDatabase.ExecuteTransaction((conn, trans) => ExecuteAddItem(request, conn, trans, useTransaction: true));
        }
        else
        {
            ExecuteAddItem(request, null, null, useTransaction: false);
        }

        return Task.CompletedTask;
    }

    private void ExecuteAddItem(MutasiBrgAddItemCommand request, IDbConnection? conn, IDbTransaction? trans, bool useTransaction)
    {
        // 2. Validate MutasiBrg existence and Draft state
        var key = MutasiBrgModel.Key(request.MutasiBrgId);
        var mutasiMaybe = useTransaction
            ? _mutasiBrgRepo.LoadEntityForUpdate(key, conn!, trans!)
            : _mutasiBrgRepo.LoadEntity(key);

        if (!mutasiMaybe.HasValue)
            throw new KeyNotFoundException($"MutasiBrg with Id '{request.MutasiBrgId}' not found");

        var mutasi = mutasiMaybe.Value;
        if (mutasi.State != MutasiBrgStateEnum.Draft)
            throw new InvalidOperationException($"MutasiBrg '{request.MutasiBrgId}' is not in Draft state (Current: {mutasi.State})");

        // 3. Validate Barang existence and active status
        var brgMaybe = _brgRepo.LoadEntity(BarangModel.Key(request.BrgId));
        if (!brgMaybe.HasValue)
            throw new KeyNotFoundException($"BrgId '{request.BrgId}' not found");

        var brg = brgMaybe.Value;
        if (!brg.IsAktif)
            throw new InvalidOperationException($"Barang '{brg.BrgName}' ({brg.BrgId}) berstatus Non-Aktif.");

        // 4. Validate Satuan existence
        var satuanMaybe = _satuanRepo.LoadEntity(SatuanType.Key(request.SatuanId));
        if (!satuanMaybe.HasValue)
            throw new KeyNotFoundException($"SatuanId '{request.SatuanId}' not found");

        var satuan = satuanMaybe.Value;

        // 5. Validate pharmacy batch and expiration requirements
        var groupRekDkId = brg.GroupRekDk?.GroupRekDkId ?? string.Empty;
        var normalizedBatchNo = (request.BatchNo ?? string.Empty).Trim();
        var normalizedExpiredDate = MutasiBrgBatchValidationHelper.ValidateAndNormalizePharmacyExpiredDate(
            brg.BrgId,
            groupRekDkId,
            mutasi.LayananAsal.LayananId,
            normalizedBatchNo,
            request.ExpiredDate,
            _legacyStockReadPort);

        // 5b. Validate batch availability against active stock at source unit
        if (_legacyStockReadPort is not null)
        {
            var existingItems = mutasi.ListItem
                .Where(x => string.Equals(x.Brg.BrgId.Trim(), brg.BrgId.Trim(), StringComparison.OrdinalIgnoreCase)
                         && string.Equals((x.BatchNo ?? string.Empty).Trim(), normalizedBatchNo, StringComparison.OrdinalIgnoreCase))
                .Select(x => (x.Brg.BrgId, x.BatchNo ?? string.Empty, x.ExpiredDate ?? string.Empty, x.QtyKirim));

            MutasiBrgBatchValidationHelper.ValidateBatchAvailability(
                _legacyStockReadPort,
                mutasi.LayananAsal.LayananId,
                existingItems.Append((brg.BrgId, normalizedBatchNo, normalizedExpiredDate, request.QtyKirim)));
        }

        // 6. Add item and save
        var item = MutasiBrgItemModel.Create(
            brg: brg.ToReff(),
            batchNo: request.BatchNo ?? string.Empty,
            expiredDate: normalizedExpiredDate,
            qtyKirim: request.QtyKirim,
            satuan: satuan);

        mutasi.AddItem(item);

        if (useTransaction)
            _mutasiBrgRepo.SaveChanges(mutasi, conn!, trans!);
        else
            _mutasiBrgRepo.SaveChanges(mutasi);
    }
}
