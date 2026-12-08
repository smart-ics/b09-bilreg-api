using System.Data;
using Ardalis.GuardClauses;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using MediatR;

namespace Bilreg.Application.InventoryContext.MutasiFeature.UseCases;

public record MutasiBrgRemoveItemCommand(
    string MutasiBrgId,
    int NoUrut,
    string UserId = ""
) : IRequest, IMutasiBrgKey;

public class MutasiBrgRemoveItemHandler : IRequestHandler<MutasiBrgRemoveItemCommand>
{
    private readonly IMutasiBrgRepo _mutasiBrgRepo;
    private readonly ISqlDatabase? _sqlDatabase;

    public MutasiBrgRemoveItemHandler(
        IMutasiBrgRepo mutasiBrgRepo,
        ISqlDatabase? sqlDatabase = null)
    {
        _mutasiBrgRepo = mutasiBrgRepo;
        _sqlDatabase = sqlDatabase;
    }

    public Task Handle(MutasiBrgRemoveItemCommand request, CancellationToken cancellationToken)
    {
        // 1. Guard input
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.MutasiBrgId, nameof(request.MutasiBrgId));
        Guard.Against.NegativeOrZero(request.NoUrut, nameof(request.NoUrut));

        if (_sqlDatabase is not null)
        {
            _sqlDatabase.ExecuteTransaction((conn, trans) => ExecuteRemoveItem(request, conn, trans, useTransaction: true));
        }
        else
        {
            ExecuteRemoveItem(request, null, null, useTransaction: false);
        }

        return Task.CompletedTask;
    }

    private void ExecuteRemoveItem(MutasiBrgRemoveItemCommand request, IDbConnection? conn, IDbTransaction? trans, bool useTransaction)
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

        // 3. Remove item and save
        mutasi.RemoveItem(request.NoUrut);

        if (useTransaction)
            _mutasiBrgRepo.SaveChanges(mutasi, conn!, trans!);
        else
            _mutasiBrgRepo.SaveChanges(mutasi);
    }
}
