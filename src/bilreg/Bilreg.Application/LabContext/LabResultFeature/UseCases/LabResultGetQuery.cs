using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultGetQuery(string OrderId) : IRequest<LabResultView>;

public record LabResultView(
    bool HasDocument,
    string ResultDocumentId,
    string OrderId,
    int VersionNo,
    bool IsCurrentVersion,
    int ResultSource,
    int ResultStatus,
    DateTime RecordedDate,
    string RecordedUserId,
    DateTime VerifiedDate,
    string VerifiedUserId,
    IEnumerable<LabResultItemView> Items,
    string ExpertiseNote = "",
    string CriticalNote = "",
    string AmendmentReason = "",
    string PreviousVersionId = "",
    DateTime? AmendedDate = null,
    string AmendedUserId = "",
    int FilledItemCount = 0,
    int TotalItemCount = 0,
    bool HasPendingMandatory = false,
    string? SnomedSpecimenCode = null,
    string? SatuSehatStagingStatus = null);

public record LabResultItemView(
    int ItemNo,
    string ComponentId,
    string TestId,
    string TestName,
    string ComponentCode,
    string ComponentName,
    int SequenceNo,
    int ResultType,
    decimal NumericValue,
    string TextValue,
    string OptionValue,
    string NarrativeValue,
    string Unit,
    string ReferenceRangeText,
    bool IsMandatory,
    int FlagStatus,
    bool IsValueFilled = true,
    string? LoincCode = null,
    string? LoincScale = null,
    string? ResultTerminologyCode = null);

public class LabResultGetHandler : IRequestHandler<LabResultGetQuery, LabResultView>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;

    public LabResultGetHandler(ILabOrderRepo labOrderRepo, ILabResultDocumentRepo labResultDocumentRepo)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
    }

    public Task<LabResultView> Handle(LabResultGetQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));

        _ = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        var empty = new LabResultView(
            HasDocument: false,
            ResultDocumentId: "",
            OrderId: request.OrderId,
            VersionNo: 0,
            IsCurrentVersion: false,
            ResultSource: 0,
            ResultStatus: 0,
            RecordedDate: new DateTime(3000, 1, 1),
            RecordedUserId: "",
            VerifiedDate: new DateTime(3000, 1, 1),
            VerifiedUserId: "",
            Items: Array.Empty<LabResultItemView>(),
            ExpertiseNote: "",
            CriticalNote: "",
            AmendmentReason: "",
            PreviousVersionId: "",
            AmendedDate: null,
            AmendedUserId: "",
            FilledItemCount: 0,
            TotalItemCount: 0,
            HasPendingMandatory: false);

        return Task.FromResult(
            _labResultDocumentRepo.LoadByOrderId(request.OrderId).Match(
                onSome: m => new LabResultView(
                    HasDocument: true,
                    m.ResultDocumentId,
                    m.OrderId,
                    m.VersionNo,
                    m.IsCurrentVersion,
                    (int)m.ResultSource,
                    (int)m.ResultStatus,
                    m.RecordedDate,
                    m.RecordedUserId,
                    m.VerifiedDate,
                    m.VerifiedUserId,
                    m.Items.Select(x => new LabResultItemView(
                        x.ItemNo,
                        x.ComponentId,
                        x.TestId,
                        x.TestName,
                        x.ComponentCode,
                        x.ComponentName,
                        x.SequenceNo,
                        (int)x.ResultType,
                        x.NumericValue,
                        x.TextValue,
                        x.OptionValue,
                        x.NarrativeValue,
                        x.Unit,
                        x.ReferenceRangeText,
                        x.IsMandatory,
                        (int)x.FlagStatus,
                        x.IsValueFilled,
                        x.LoincCode,
                        x.LoincScale?.ToString(),
                        x.ResultTerminologyCode)).ToList(),
                    m.ExpertiseNote ?? string.Empty,
                    m.CriticalNote ?? string.Empty,
                    m.AmendmentReason ?? string.Empty,
                    m.PreviousVersionId ?? string.Empty,
                    m.AmendedDate == default || m.AmendedDate == new DateTime(3000, 1, 1) || m.AmendedDate.Year >= 3000 ? null : m.AmendedDate,
                    m.AmendedUserId ?? string.Empty,
                    m.FilledItemCount,
                    m.TotalItemCount,
                    m.HasPendingMandatory,
                    m.SnomedSpecimenCode,
                    m.SatuSehatStagingStatus),
                onNone: () => empty));
    }

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
