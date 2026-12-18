using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadOrderFeature.UseCases;

public record RadTarifModalityDeleteCmd(string TarifId) : IRequest;

public class RadTarifModalityDeleteHandler : IRequestHandler<RadTarifModalityDeleteCmd>
{
    private readonly IRadTarifModalityDal _dal;

    public RadTarifModalityDeleteHandler(IRadTarifModalityDal dal)
    {
        _dal = dal;
    }

    public Task Handle(RadTarifModalityDeleteCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.TarifId, nameof(request.TarifId));

        var tarifId = request.TarifId.Trim();
        var existing = _dal.GetData(tarifId)
            ?? throw new KeyNotFoundException($"Pemetaan Tarif-Modalitas '{tarifId}' tidak ditemukan.");

        if (_dal.IsTarifUsed(existing.TarifId))
        {
            throw new InvalidOperationException(
                $"Pemetaan Tarif-Modalitas '{existing.TarifName}' ({existing.TarifId}) tidak dapat dihapus karena sudah digunakan pada transaksi order radiologi (BILRG_RadOrderItem). Silakan non-aktifkan saja.");
        }

        _dal.Delete(existing.TarifId);
        return Task.CompletedTask;
    }
}
