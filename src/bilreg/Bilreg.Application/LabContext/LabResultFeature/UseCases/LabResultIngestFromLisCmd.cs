using System.Globalization;
using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultIngestItemDto(
    string ComponentCode,
    string Value,
    string Unit = "",
    string ReferenceRangeText = "",
    string Flag = "",
    string? LoincCode = null,
    string? ResultTerminologyCode = null);

public record LabResultIngestFromLisCmd(
    string OrderId,
    string LisRefNo,
    string ValidatorName,
    DateTime ValidatedDate,
    IEnumerable<LabResultIngestItemDto> Items,
    string CriticalNote = "",
    string? SnomedSpecimenCode = null) : IRequest
{
    public string OrderNo => OrderId;

    public LabResultIngestFromLisCmd(
        string orderId,
        string lisRefNo,
        string validatorName,
        DateTime validatedDate,
        string criticalNote,
        IEnumerable<LabResultIngestItemDto> items,
        string? snomedSpecimenCode = null)
        : this(orderId, lisRefNo, validatorName, validatedDate, items, criticalNote, snomedSpecimenCode)
    {
    }
}

public class LabResultIngestFromLisHandler : IRequestHandler<LabResultIngestFromLisCmd>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;
    private readonly ILabResultScaffoldService _scaffoldService;
    private readonly ITglJamProvider? _tglJamProvider;

    public LabResultIngestFromLisHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ILabResultScaffoldService scaffoldService,
        ITglJamProvider? tglJamProvider = null)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
        _scaffoldService = scaffoldService;
        _tglJamProvider = tglJamProvider;
    }

    public Task Handle(LabResultIngestFromLisCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.ValidatorName, nameof(request.ValidatorName));
        Guard.Against.Null(request.Items, nameof(request.Items));

        var validatedDate = request.ValidatedDate != default
            ? (request.ValidatedDate.Kind == DateTimeKind.Utc
                ? request.ValidatedDate.ToLocalTime()
                : request.ValidatedDate)
            : _tglJamProvider?.Now ?? DateTime.Now;

        var order = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        if (order.LabOrderStatus != LabOrderStatusEnum.Charged
            && order.LabOrderStatus != LabOrderStatusEnum.Collected
            && order.LabOrderStatus != LabOrderStatusEnum.Recorded
            && order.LabOrderStatus != LabOrderStatusEnum.Verified)
        {
            throw new InvalidOperationException(
                $"LabOrder '{request.OrderId}' berstatus {order.LabOrderStatus}; ingesti hasil LIS tidak diperbolehkan.");
        }

        var scaffold = _scaffoldService.BuildFromOrder(order);

        var incomingByCode = request.Items
            .Where(x => !string.IsNullOrWhiteSpace(x.ComponentCode))
            .GroupBy(x => x.ComponentCode.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        var existingDoc = _labResultDocumentRepo.LoadByOrderId(request.OrderId);
        var existingItemByTestAndComponentId = existingDoc.HasValue
            ? existingDoc.Value.Items
                .GroupBy(x => $"{x.TestId}|{x.ComponentId}", StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, LabResultItemModel>(StringComparer.OrdinalIgnoreCase);

        var resultItems = new List<LabResultItemModel>();
        var itemNo = 1;

        foreach (var line in scaffold)
        {
            var compCode = line.ComponentCode.Trim();
            if (incomingByCode.TryGetValue(compCode, out var lisItem))
            {
                var unit = !string.IsNullOrWhiteSpace(lisItem.Unit) ? lisItem.Unit.Trim() : line.Unit;
                var refRange = !string.IsNullOrWhiteSpace(lisItem.ReferenceRangeText)
                    ? lisItem.ReferenceRangeText.Trim()
                    : line.ReferenceRangeText;

                var isValueFilled = !string.IsNullOrWhiteSpace(lisItem.Value);
                var (numVal, textVal, optVal, narrVal) = ParseIncomingValue(line.ResultType, lisItem.Value);

                var flag = isValueFilled
                    ? MapLisFlag(lisItem.Flag) ?? LabResultFlagging.Compute(
                        line.ResultType, numVal, textVal, optVal, refRange,
                        line.RefRangeLow, line.RefRangeHigh, line.CritLow, line.CritHigh)
                    : LabResultFlagEnum.Normal;

                var loincCode = !string.IsNullOrWhiteSpace(lisItem.LoincCode)
                    ? lisItem.LoincCode.Trim()
                    : line.LoincCode;

                var resultTerminologyCode = isValueFilled
                    ? ResolveLisResultTerminologyCode(lisItem.ResultTerminologyCode, line, flag, numVal, refRange, optVal, textVal)
                    : null;

                resultItems.Add(new LabResultItemModel(
                    itemNo++,
                    line.ComponentId,
                    line.TestDefinitionId,
                    line.LabTestName,
                    line.ComponentCode,
                    line.ComponentName,
                    line.SequenceNo,
                    line.ResultType,
                    numVal,
                    textVal,
                    optVal,
                    narrVal,
                    unit,
                    refRange,
                    line.IsMandatory,
                    flag,
                    isValueFilled,
                    loincCode,
                    line.LoincScale,
                    resultTerminologyCode,
                    line.RefRangeLow,
                    line.RefRangeHigh,
                    line.CritLow,
                    line.CritHigh));
            }
            else if (existingItemByTestAndComponentId.TryGetValue($"{line.TestDefinitionId}|{line.ComponentId}", out var existingItem) && HasValue(existingItem))
            {
                resultItems.Add(new LabResultItemModel(
                    itemNo++,
                    line.ComponentId,
                    line.TestDefinitionId,
                    line.LabTestName,
                    line.ComponentCode,
                    line.ComponentName,
                    line.SequenceNo,
                    line.ResultType,
                    existingItem.NumericValue,
                    existingItem.TextValue,
                    existingItem.OptionValue,
                    existingItem.NarrativeValue,
                    existingItem.Unit,
                    existingItem.ReferenceRangeText,
                    line.IsMandatory,
                    existingItem.FlagStatus,
                    existingItem.IsValueFilled,
                    existingItem.LoincCode ?? line.LoincCode,
                    existingItem.LoincScale ?? line.LoincScale,
                    existingItem.ResultTerminologyCode,
                    existingItem.RefRangeLow ?? line.RefRangeLow,
                    existingItem.RefRangeHigh ?? line.RefRangeHigh,
                    existingItem.CritLow ?? line.CritLow,
                    existingItem.CritHigh ?? line.CritHigh));
            }
            else
            {
                // Partial result: unreceived scaffold component remains empty
                resultItems.Add(new LabResultItemModel(
                    itemNo++,
                    line.ComponentId,
                    line.TestDefinitionId,
                    line.LabTestName,
                    line.ComponentCode,
                    line.ComponentName,
                    line.SequenceNo,
                    line.ResultType,
                    0m,
                    "",
                    "",
                    "",
                    line.Unit,
                    line.ReferenceRangeText,
                    line.IsMandatory,
                    LabResultFlagEnum.Normal,
                    IsValueFilled: false,
                    LoincCode: line.LoincCode,
                    LoincScale: line.LoincScale,
                    RefRangeLow: line.RefRangeLow,
                    RefRangeHigh: line.RefRangeHigh,
                    CritLow: line.CritLow,
                    CritHigh: line.CritHigh));
            }
        }

        var snomedSpecimenCode = !string.IsNullOrWhiteSpace(request.SnomedSpecimenCode)
            ? request.SnomedSpecimenCode.Trim()
            : order.Items.Select(i => i.SnomedSpecimenCode).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
              ?? (existingDoc.HasValue ? existingDoc.Value.SnomedSpecimenCode : null);

        var expertiseNote = existingDoc.HasValue ? existingDoc.Value.ExpertiseNote : "";
        var audit = new AuditInfoType(request.ValidatorName, validatedDate);
        var resultDoc = LabResultDocumentModel.CreateFromLisIngestion(
            request.OrderId,
            resultItems,
            request.ValidatorName,
            validatedDate,
            audit,
            request.CriticalNote,
            expertiseNote,
            snomedSpecimenCode);

        // Update order status to Verified
        if (order.LabOrderStatus == LabOrderStatusEnum.Charged || order.LabOrderStatus == LabOrderStatusEnum.Collected)
        {
            order.MarkRecorded(request.ValidatorName, validatedDate);
        }

        if (order.LabOrderStatus == LabOrderStatusEnum.Recorded)
        {
            order.MarkVerified(request.ValidatorName, validatedDate);
        }
        else if (order.LabOrderStatus == LabOrderStatusEnum.Verified)
        {
            order.AuditTrail.Modif(request.ValidatorName, validatedDate);
        }

        using var trans = TransHelper.NewScope();
        if (existingDoc.HasValue)
        {
            _labResultDocumentRepo.DeleteEntity(existingDoc.Value);
        }
        _labOrderRepo.SaveChanges(order);
        _labResultDocumentRepo.SaveChanges(resultDoc);
        trans.Complete();

        return Task.CompletedTask;
    }

    private static string? ResolveLisResultTerminologyCode(
        string? lisResultTerminologyCode,
        LabResultScaffoldLine line,
        LabResultFlagEnum flag,
        decimal numericValue,
        string refRange,
        string optionValue,
        string textValue)
    {
        if (!string.IsNullOrWhiteSpace(lisResultTerminologyCode))
            return lisResultTerminologyCode.Trim();

        if (line.LoincScale == LoincScaleEnum.Narrative)
            return null;

        if (line.LoincScale == LoincScaleEnum.Quantitative)
            return LabResultTerminologyMapper.ToHl7ObservationInterpretation(flag, numericValue, refRange);

        if ((line.LoincScale == LoincScaleEnum.Nominal || line.LoincScale == LoincScaleEnum.Ordinal) && line.Options is { Count: > 0 })
        {
            var candidate = !string.IsNullOrWhiteSpace(optionValue) ? optionValue.Trim() : textValue.Trim();
            if (candidate.Length > 0)
            {
                var matched = line.Options.FirstOrDefault(o =>
                    o.IsActive &&
                    (string.Equals(o.OptionValue, candidate, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(o.OptionLabel, candidate, StringComparison.OrdinalIgnoreCase)));
                if (matched != null && !string.IsNullOrWhiteSpace(matched.TerminologyCode))
                    return matched.TerminologyCode.Trim();
            }
        }

        return null;
    }

    private static LabResultFlagEnum? MapLisFlag(string? flag)
    {
        if (string.IsNullOrWhiteSpace(flag))
            return null;

        var trimmed = flag.Trim();
        return trimmed.ToUpperInvariant() switch
        {
            "L" or "LOW" or "<" => LabResultFlagEnum.Low,
            "H" or "HIGH" or ">" => LabResultFlagEnum.High,
            "C" or "CRIT" or "CRITICAL" or "PANIC" => LabResultFlagEnum.Critical,
            "N" or "NORM" or "NORMAL" => LabResultFlagEnum.Normal,
            _ => null
        };
    }

    private static (decimal Numeric, string Text, string Option, string Narrative) ParseIncomingValue(
        LabResultTypeEnum resultType,
        string? rawValue)
    {
        var val = rawValue?.Trim() ?? string.Empty;
        return resultType switch
        {
            LabResultTypeEnum.Numeric => TryParseNumeric(val),
            LabResultTypeEnum.Text => (0m, Truncate(val, 500), "", ""),
            LabResultTypeEnum.Option => (0m, "", Truncate(val, 200), ""),
            LabResultTypeEnum.Narrative => (0m, "", "", Truncate(val, 4000)),
            _ => (0m, Truncate(val, 500), "", "")
        };
    }

    private static (decimal Numeric, string Text, string Option, string Narrative) TryParseNumeric(string val)
    {
        if (string.IsNullOrWhiteSpace(val))
            return (0m, "", "", "");

        if (decimal.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var num) ||
            decimal.TryParse(val, NumberStyles.Any, CultureInfo.CurrentCulture, out num))
        {
            return (num, "", "", "");
        }

        return (0m, Truncate(val, 500), "", "");
    }

    private static string Truncate(string text, int maxLen)
        => text.Length <= maxLen ? text : text[..maxLen];

    private static bool HasValue(LabResultItemModel item) => item.IsValueFilled;

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
