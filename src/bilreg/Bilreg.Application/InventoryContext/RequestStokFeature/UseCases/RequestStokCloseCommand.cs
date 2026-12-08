using Ardalis.GuardClauses;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.RequestStokFeature.UseCases;

public record RequestStokCloseCommand(
    string RequestStokId,
    string UserId
) : IRequest<RequestStokCloseResponse>, IRequestStokKey;

public record RequestStokCloseResponse(
    string RequestStokId,
    string LayananId,
    bool IsClosed
);

public class RequestStokCloseHandler
    : IRequestHandler<RequestStokCloseCommand, RequestStokCloseResponse>
{
    private readonly IRequestStokRepo _requestStokRepo;
    private readonly ISqlDatabase _sqlDatabase;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IRequestStokRefreshNotifier _refreshNotifier;

    public RequestStokCloseHandler(
        IRequestStokRepo requestStokRepo,
        ISqlDatabase sqlDatabase,
        ITglJamProvider tglJamProvider,
        IRequestStokRefreshNotifier? refreshNotifier = null)
    {
        _requestStokRepo = requestStokRepo;
        _sqlDatabase = sqlDatabase;
        _tglJamProvider = tglJamProvider;
        _refreshNotifier = refreshNotifier ?? new NullRequestStokRefreshNotifier();
    }

    public async Task<RequestStokCloseResponse> Handle(
        RequestStokCloseCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.RequestStokId, nameof(request.RequestStokId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var requestStokId = request.RequestStokId.Trim();
        var userId = request.UserId.Trim();
        var now = _tglJamProvider.Now;

        RequestStokCloseResponse? response = null;

        _sqlDatabase.ExecuteTransaction((conn, trans) =>
        {
            var maybe = _requestStokRepo.LoadEntityForUpdate(RequestStokModel.Key(requestStokId), conn, trans);
            if (!maybe.HasValue)
                throw new KeyNotFoundException($"RequestStokId '{requestStokId}' not found.");

            var model = maybe.Value;
            model.Close(userId, now);
            _requestStokRepo.SaveChanges(model, conn, trans);

            response = new RequestStokCloseResponse(model.RequestStokId, model.Layanan.LayananId, model.IsClosed);
        });

        try
        {
            await _refreshNotifier.NotifyRefreshAsync(response!.LayananId, "Close", cancellationToken);
        }
        catch
        {
            // Best-effort notification after commit
        }

        return response!;
    }
}
