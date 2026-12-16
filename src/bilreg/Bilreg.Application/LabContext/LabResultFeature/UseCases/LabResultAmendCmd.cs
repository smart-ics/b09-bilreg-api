using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultAmendTerminologyOverrideDto(
    string ComponentId,
    string? LoincCode = null,
    string? LoincScale = null,
    string? ResultTerminologyCode = null);

public record LabResultAmendCmd(
    string OrderId,
    string Reason,
    string AmendedBy,
    string? SnomedSpecimenCode = null,
    IEnumerable<LabResultAmendTerminologyOverrideDto>? TerminologyOverrides = null)
    : IRequest;

public class LabResultAmendHandler : IRequestHandler<LabResultAmendCmd>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;
    private readonly ILabResultScaffoldService _scaffoldService;
    private readonly ITglJamProvider _tglJamProvider;

    public LabResultAmendHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ILabResultScaffoldService scaffoldService,
        ITglJamProvider tglJamProvider)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
        _scaffoldService = scaffoldService;
        _tglJamProvider = tglJamProvider;
    }

    public Task Handle(LabResultAmendCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.Reason, nameof(request.Reason));
        Guard.Against.NullOrWhiteSpace(request.AmendedBy, nameof(request.AmendedBy));

        var order = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        if (order.LabOrderStatus != LabOrderStatusEnum.Verified
            && order.LabOrderStatus != LabOrderStatusEnum.Released)
            throw new InvalidOperationException(
                $"LabOrder '{request.OrderId}' berstatus {order.LabOrderStatus}; amend hanya diperbolehkan saat Verified atau Released.");

        var current = _labResultDocumentRepo.LoadByOrderId(request.OrderId)
            .GetValueOrThrow($"LabResultDocument untuk order '{request.OrderId}' tidak ditemukan.");

        if (current.ResultStatus != LabResultStatusEnum.Verified
            && current.ResultStatus != LabResultStatusEnum.Released)
            throw new InvalidOperationException(
                $"Hasil untuk order '{request.OrderId}' berstatus {current.ResultStatus}; amend hanya diperbolehkan untuk hasil Verified atau Released.");

        var scaffold = _scaffoldService.BuildFromOrder(order);
        var regeneratedItems = _scaffoldService.BuildStructureOnlyItems(scaffold)
            .Select(item => ApplyInheritedAndOverrideTerminology(item, current.Items, request.TerminologyOverrides))
            .ToList();

        var amendedAt = _tglJamProvider.Now;
        var (retired, newVersion) = current.AmendVerifiedToNewVersion(
            regeneratedItems,
            request.Reason,
            request.AmendedBy,
            amendedAt);

        if (!string.IsNullOrWhiteSpace(request.SnomedSpecimenCode))
            newVersion.SetSnomedSpecimenCode(request.SnomedSpecimenCode);

        order.ReturnToRecordedAfterResultAmendment(request.AmendedBy, amendedAt);

        using var trans = TransHelper.NewScope();
        _labOrderRepo.SaveChanges(order);
        _labResultDocumentRepo.SaveChanges(retired);
        _labResultDocumentRepo.SaveChanges(newVersion);
        trans.Complete();

        return Task.CompletedTask;
    }

    private static LabResultItemModel ApplyInheritedAndOverrideTerminology(
        LabResultItemModel item,
        IReadOnlyList<LabResultItemModel> previousItems,
        IEnumerable<LabResultAmendTerminologyOverrideDto>? overrides)
    {
        var prev = previousItems.FirstOrDefault(p =>
            string.Equals(p.TestId, item.TestId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.ComponentId, item.ComponentId, StringComparison.OrdinalIgnoreCase))
            ?? previousItems.FirstOrDefault(p =>
                string.Equals(p.ComponentId, item.ComponentId, StringComparison.OrdinalIgnoreCase));

        var ov = overrides?.FirstOrDefault(o =>
            string.Equals(o.ComponentId?.Trim(), item.ComponentId, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(item.ComponentCode) &&
             string.Equals(o.ComponentId?.Trim(), item.ComponentCode, StringComparison.OrdinalIgnoreCase)));

        var loincCode = !string.IsNullOrWhiteSpace(ov?.LoincCode)
            ? ov.LoincCode.Trim()
            : prev?.LoincCode ?? item.LoincCode;

        LoincScaleEnum? loincScale = Enum.TryParse<LoincScaleEnum>(ov?.LoincScale, ignoreCase: true, out var parsedScale) && Enum.IsDefined(typeof(LoincScaleEnum), parsedScale)
            ? parsedScale
            : prev?.LoincScale ?? item.LoincScale;

        var resultTerminologyCode = !string.IsNullOrWhiteSpace(ov?.ResultTerminologyCode)
            ? ov.ResultTerminologyCode.Trim()
            : prev?.ResultTerminologyCode ?? item.ResultTerminologyCode;

        return item with
        {
            LoincCode = loincCode,
            LoincScale = loincScale,
            ResultTerminologyCode = resultTerminologyCode
        };
    }

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
