using Ardalis.GuardClauses;
using Bilreg.Domain.PurchaseContext.ReturBeliFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PurchaseContext.ReturBeliFeature.UseCases;

public record ReturBeliVoidDraftCommand(
    string ReturBeliId,
    string UserId,
    string? VoidReason = null,
    DateTime? VoidedAt = null
) : IRequest<ReturBeliVoidDraftResponse>, IReturBeliKey;

public record ReturBeliVoidDraftResponse(
    string ReturBeliId,
    string Status
);

public class ReturBeliVoidDraftHandler
    : IRequestHandler<ReturBeliVoidDraftCommand, ReturBeliVoidDraftResponse>
{
    private readonly IReturBeliRepo _returBeliRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public ReturBeliVoidDraftHandler(
        IReturBeliRepo returBeliRepo,
        ITglJamProvider tglJamProvider)
    {
        _returBeliRepo = returBeliRepo;
        _tglJamProvider = tglJamProvider;
    }

    public ReturBeliVoidDraftHandler(IReturBeliRepo returBeliRepo)
        : this(returBeliRepo, new DefaultTglJamProvider())
    {
    }

    private sealed class DefaultTglJamProvider : ITglJamProvider
    {
        public DateTime Now => DateTime.Now;
    }

    public Task<ReturBeliVoidDraftResponse> Handle(
        ReturBeliVoidDraftCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.ReturBeliId, nameof(request.ReturBeliId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var model = _returBeliRepo.LoadEntity(ReturBeliModel.Key(request.ReturBeliId))
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Dokumen retur beli '{request.ReturBeliId}' tidak ditemukan.")
            );

        var voidedAt = request.VoidedAt ?? _tglJamProvider.Now;
        model.VoidDraft(request.UserId, voidedAt, request.VoidReason);

        _returBeliRepo.SaveChanges(model);

        return Task.FromResult(new ReturBeliVoidDraftResponse(model.ReturBeliId, model.Status.ToString()));
    }
}
