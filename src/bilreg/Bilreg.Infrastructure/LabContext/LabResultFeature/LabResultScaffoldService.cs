using System.Globalization;
using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.LabContext.LabTestDefinitionFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public class LabResultScaffoldService : ILabResultScaffoldService
{
    private readonly ILabComponentMasterRepo? _componentMasterRepo;
    private readonly ILabTestDefinitionRepo? _testDefinitionRepo;
    private readonly ILabSpecimenMasterRepo? _specimenMasterRepo;

    public LabResultScaffoldService(
        ILabComponentMasterRepo? componentMasterRepo = null,
        ILabTestDefinitionRepo? testDefinitionRepo = null,
        ILabSpecimenMasterRepo? specimenMasterRepo = null)
    {
        _componentMasterRepo = componentMasterRepo;
        _testDefinitionRepo = testDefinitionRepo;
        _specimenMasterRepo = specimenMasterRepo;
    }

    public IReadOnlyList<LabResultScaffoldLine> BuildFromOrder(LabOrderModel order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var masterCache = new Dictionary<string, LabComponentMasterModel?>(StringComparer.OrdinalIgnoreCase);
        var specimenCache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var itemByNo = order.Items.ToDictionary(x => x.ItemNo);

        var isPa = order.ServiceType == LaboratoryServiceType.AnatomicalPathology
            || order.Items.Any(i => i.DisciplineId.StartsWith("DISC-PA", StringComparison.OrdinalIgnoreCase));

        var isMicro = order.ServiceType == LaboratoryServiceType.Microbiology
            || order.Items.Any(i => i.DisciplineId.Equals("DISC-MIK", StringComparison.OrdinalIgnoreCase));

        if (isPa && !order.ItemComponents.Any(c => c.ComponentCode.StartsWith("PA_", StringComparison.OrdinalIgnoreCase)))
        {
            var primaryItem = order.Items.FirstOrDefault();
            var testDefId = primaryItem?.TestDefinitionId ?? "PA-01";
            var testName = primaryItem?.LabTestName ?? "Patologi Anatomi";
            var snomedSpecimen = ResolveItemSnomedSpecimenCode(specimenCache, primaryItem);

            LabResultScaffoldLine MakePaLine(string code, string name, LabResultTypeEnum type, int seq)
            {
                var (loincCode, loincScale, options) = ResolveComponentTerminology(masterCache, code, code, null, null);
                return new LabResultScaffoldLine(
                    code, code, name, type, "", "", seq, false, testDefId, testName,
                    loincCode, loincScale, snomedSpecimen, options);
            }

            var lines = new List<LabResultScaffoldLine>
            {
                MakePaLine("PA_REG_NO", "Nomor Registrasi PA", LabResultTypeEnum.Text, 1),
                MakePaLine("PA_SLIDE_NO", "Nomor Sediaan / Slide", LabResultTypeEnum.Text, 2),
                MakePaLine("PA_SPECIMEN_SITE", "Asal / Lokasi Jaringan", LabResultTypeEnum.Text, 3),
                MakePaLine("PA_MACROSCOPIC", "Pemeriksaan Makroskopis", LabResultTypeEnum.Narrative, 4),
                MakePaLine("PA_SPECIMEN_ADEQUACY", "Kecukupan Sediaan (Adekuasi)", LabResultTypeEnum.Narrative, 5),
                MakePaLine("PA_MICROSCOPIC", "Pemeriksaan Mikroskopis", LabResultTypeEnum.Narrative, 6),
                MakePaLine("PA_CONCLUSION", "Kesimpulan / Diagnosis Patologi", LabResultTypeEnum.Narrative, 7),
                MakePaLine("PA_RECOMMENDATION", "Rekomendasi Klinis", LabResultTypeEnum.Narrative, 8),
                MakePaLine("PA_SNOMED", "Kode Morfologi (ICD-O / SNOMED)", LabResultTypeEnum.Text, 9),
            };

            foreach (var comp in order.ItemComponents)
            {
                if (!lines.Any(l => l.ComponentCode.Equals(comp.ComponentCode, StringComparison.OrdinalIgnoreCase)))
                {
                    var itemSpecimen = itemByNo.TryGetValue(comp.ItemNo, out var ordItem)
                        ? ResolveItemSnomedSpecimenCode(specimenCache, ordItem)
                        : snomedSpecimen;
                    var (loincCode, loincScale, options) = ResolveComponentTerminology(
                        masterCache, comp.ComponentId, comp.ComponentCode, comp.LoincCode, comp.LoincScale);

                    lines.Add(new LabResultScaffoldLine(
                        comp.ComponentId,
                        comp.ComponentCode,
                        comp.ComponentName,
                        (LabResultTypeEnum)comp.ResultType,
                        comp.Unit,
                        comp.ReferenceRangeText,
                        lines.Count + 1,
                        false,
                        testDefId,
                        testName,
                        loincCode,
                        loincScale,
                        itemSpecimen,
                        options,
                        comp.RefRangeLow,
                        comp.RefRangeHigh,
                        comp.CritLow,
                        comp.CritHigh));
                }
            }

            return lines;
        }

        if (isMicro && !order.ItemComponents.Any(c => c.ComponentCode.StartsWith("MIC_", StringComparison.OrdinalIgnoreCase)))
        {
            var primaryItem = order.Items.FirstOrDefault();
            var testDefId = primaryItem?.TestDefinitionId ?? "MIC-01";
            var testName = primaryItem?.LabTestName ?? "Mikrobiologi";
            var snomedSpecimen = ResolveItemSnomedSpecimenCode(specimenCache, primaryItem);

            LabResultScaffoldLine MakeMicroLine(string code, string name, LabResultTypeEnum type, string unit, string refRange, int seq)
            {
                var (loincCode, loincScale, options) = ResolveComponentTerminology(masterCache, code, code, null, null);
                return new LabResultScaffoldLine(
                    code, code, name, type, unit, refRange, seq, false, testDefId, testName,
                    loincCode, loincScale, snomedSpecimen, options);
            }

            var lines = new List<LabResultScaffoldLine>
            {
                MakeMicroLine("MIC_DIRECT_SMEAR", "Pemeriksaan Mikroskopis Langsung", LabResultTypeEnum.Text, "", "", 1),
                MakeMicroLine("MIC_GROWTH_STATUS", "Pertumbuhan Kuman", LabResultTypeEnum.Option, "", "Tidak Ada Pertumbuhan", 2),
                MakeMicroLine("MIC_COLONY_COUNT", "Hitung Koloni", LabResultTypeEnum.Text, "CFU/mL", "", 3),
                MakeMicroLine("MIC_ISOLATED_ORGANISM", "Organisme yang Ditemukan", LabResultTypeEnum.Text, "", "", 4),
            };

            foreach (var comp in order.ItemComponents)
            {
                if (!lines.Any(l => l.ComponentCode.Equals(comp.ComponentCode, StringComparison.OrdinalIgnoreCase)))
                {
                    var itemSpecimen = itemByNo.TryGetValue(comp.ItemNo, out var ordItem)
                        ? ResolveItemSnomedSpecimenCode(specimenCache, ordItem)
                        : snomedSpecimen;
                    var (loincCode, loincScale, options) = ResolveComponentTerminology(
                        masterCache, comp.ComponentId, comp.ComponentCode, comp.LoincCode, comp.LoincScale);

                    lines.Add(new LabResultScaffoldLine(
                        comp.ComponentId,
                        comp.ComponentCode,
                        comp.ComponentName,
                        (LabResultTypeEnum)comp.ResultType,
                        comp.Unit,
                        comp.ReferenceRangeText,
                        lines.Count + 1,
                        false,
                        testDefId,
                        testName,
                        loincCode,
                        loincScale,
                        itemSpecimen,
                        options,
                        comp.RefRangeLow,
                        comp.RefRangeHigh,
                        comp.CritLow,
                        comp.CritHigh));
                }
            }

            return lines;
        }

        if (order.ItemComponents.Count == 0)
            throw new InvalidOperationException(
                "LAB_RESULT_SCAFFOLD_EMPTY: LabOrder has no component snapshots; result structure cannot be generated.");

        var stdLines = new List<LabResultScaffoldLine>();

        foreach (var component in order.ItemComponents.OrderBy(x => x.ItemNo).ThenBy(x => x.SequenceNo))
        {
            if (!itemByNo.TryGetValue(component.ItemNo, out var item))
                throw new InvalidOperationException(
                    $"LAB_RESULT_SCAFFOLD_INVALID: LabOrderItemComponent references missing ItemNo {component.ItemNo}.");

            if (!Enum.IsDefined(typeof(LabResultTypeEnum), component.ResultType))
                throw new InvalidOperationException(
                    $"LAB_RESULT_SCAFFOLD_INVALID: Unsupported ResultType {component.ResultType} on component '{component.ComponentId}'.");

            var (loincCode, loincScale, options) = ResolveComponentTerminology(
                masterCache, component.ComponentId, component.ComponentCode, component.LoincCode, component.LoincScale);
            var itemSpecimen = ResolveItemSnomedSpecimenCode(specimenCache, item);

            stdLines.Add(new LabResultScaffoldLine(
                component.ComponentId,
                component.ComponentCode,
                component.ComponentName,
                (LabResultTypeEnum)component.ResultType,
                component.Unit,
                component.ReferenceRangeText,
                component.SequenceNo,
                component.IsMandatory,
                item.TestDefinitionId,
                item.LabTestName,
                loincCode,
                loincScale,
                itemSpecimen,
                options,
                component.RefRangeLow,
                component.RefRangeHigh,
                component.CritLow,
                component.CritHigh));
        }

        return stdLines;
    }

    public IReadOnlyList<LabResultItemCapture> BuildCaptures(
        IReadOnlyList<LabResultScaffoldLine> scaffold,
        IEnumerable<LabResultRecordValueDto> values,
        IEnumerable<LabResultRecordItemInputDto>? explicitItems = null,
        LaboratoryServiceType serviceType = LaboratoryServiceType.ClinicalPathology)
    {
        ArgumentNullException.ThrowIfNull(scaffold);

        if (scaffold.Count == 0)
            throw new InvalidOperationException(
                "LAB_RESULT_SCAFFOLD_EMPTY: Result scaffold has no lines.");

        var isPaOrMicroScaffold = scaffold.Any(s =>
            s.ComponentCode.StartsWith("PA_", StringComparison.OrdinalIgnoreCase) ||
            s.ComponentCode.StartsWith("MIC_", StringComparison.OrdinalIgnoreCase));
        var isClinicalPathology = serviceType == LaboratoryServiceType.ClinicalPathology && !isPaOrMicroScaffold;

        var explicitList = explicitItems?.ToList();
        if (explicitList != null && explicitList.Count > 0)
        {
            return BuildCapturesFromExplicitItems(scaffold, explicitList, isClinicalPathology, isPaOrMicroScaffold);
        }

        ArgumentNullException.ThrowIfNull(values);
        var valueList = values.ToList();
        if (valueList.Count == 0)
            throw new ArgumentException("At least one result value is required.", nameof(values));

        var scaffoldById = scaffold
            .GroupBy(x => x.ComponentId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var scaffoldByCode = scaffold
            .Where(x => !string.IsNullOrWhiteSpace(x.ComponentCode))
            .ToLookup(x => x.ComponentCode, StringComparer.OrdinalIgnoreCase);
        var valueById = new Dictionary<string, (string Value, LabResultFlagEnum? FlagOverride, string? LoincCode, string? LoincScale, string? ResultTerminologyCode)>(StringComparer.Ordinal);
        var dynamicAstValues = new List<(string Code, string Value, LabResultFlagEnum? FlagOverride, string? LoincCode, string? LoincScale, string? ResultTerminologyCode)>();

        foreach (var entry in valueList)
        {
            if (string.IsNullOrWhiteSpace(entry.ComponentId))
                throw new ArgumentException("ComponentId is required on each value line.", nameof(values));

            var key = entry.ComponentId.Trim();
            var flagOverride = ParseFlagStatusOverride(entry.FlagStatus);
            var entryTuple = (entry.Value ?? string.Empty, flagOverride, entry.LoincCode, entry.LoincScale, entry.ResultTerminologyCode);
            if (scaffoldById.ContainsKey(key))
            {
                if (!valueById.TryAdd(key, entryTuple))
                    throw new InvalidOperationException(
                        $"LAB_RESULT_EXTRA_LINE: Duplicate value for ComponentId '{key}'.");
            }
            else
            {
                var match = scaffoldByCode[key].FirstOrDefault();
                if (match is not null)
                {
                    if (!valueById.TryAdd(match.ComponentId, entryTuple))
                        throw new InvalidOperationException(
                            $"LAB_RESULT_EXTRA_LINE: Duplicate value for ComponentId '{match.ComponentId}'.");
                }
                else if (key.StartsWith("AST_", StringComparison.OrdinalIgnoreCase) || key.StartsWith("AST", StringComparison.OrdinalIgnoreCase))
                {
                    dynamicAstValues.Add((key, entry.Value ?? string.Empty, flagOverride, entry.LoincCode, entry.LoincScale, entry.ResultTerminologyCode));
                }
                else
                {
                    throw new InvalidOperationException(
                        $"LAB_RESULT_UNKNOWN_LINE: ComponentId '{key}' is not on the server scaffold.");
                }
            }
        }

        if (valueById.Count > scaffold.Count)
            throw new InvalidOperationException(
                "LAB_RESULT_EXTRA_LINE: Too many value lines submitted for the server scaffold.");

        var captures = new List<LabResultItemCapture>();
        foreach (var line in scaffold)
        {
            var hasValue = valueById.TryGetValue(line.ComponentId, out var entryData);
            var rawValue = entryData.Value;
            var isValueFilled = hasValue && !string.IsNullOrWhiteSpace(rawValue);

            if (!isClinicalPathology && line.IsMandatory && !isValueFilled)
                throw new InvalidOperationException(
                    $"LAB_MANDATORY_COMPONENT_MISSING: Mandatory component '{line.ComponentId}' has no value.");

            // Do not record optional PA / Micro scaffold lines that were not submitted
            if (!hasValue && (isPaOrMicroScaffold ||
                              line.ComponentCode.StartsWith("PA_", StringComparison.OrdinalIgnoreCase) ||
                              line.ComponentCode.StartsWith("MIC_", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var parsed = isValueFilled
                ? ParseValue(line.ResultType, rawValue)
                : (Numeric: 0m, Text: "", Option: "", Narrative: "");

            var loincCode = NormalizeCode(entryData.LoincCode) ?? line.LoincCode;
            var loincScale = ParseLoincScale(entryData.LoincScale) ?? line.LoincScale;
            var resultTerminologyCode = isValueFilled
                ? ResolveItemTerminologyCode(loincScale, entryData.ResultTerminologyCode, line.Options, parsed.Option, parsed.Text, rawValue)
                : null;

            captures.Add(new LabResultItemCapture(
                line.ComponentId,
                line.TestDefinitionId,
                line.LabTestName,
                line.ComponentCode,
                line.ComponentName,
                line.SequenceNo,
                line.ResultType,
                parsed.Numeric,
                parsed.Text,
                parsed.Option,
                parsed.Narrative,
                line.Unit,
                line.ReferenceRangeText,
                line.IsMandatory,
                isValueFilled,
                entryData.FlagOverride,
                loincCode,
                loincScale,
                resultTerminologyCode,
                line.RefRangeLow,
                line.RefRangeHigh,
                line.CritLow,
                line.CritHigh));
        }

        foreach (var ast in dynamicAstValues)
        {
            var testDefId = scaffold.FirstOrDefault()?.TestDefinitionId ?? "MIC-01";
            var testName = scaffold.FirstOrDefault()?.LabTestName ?? "Mikrobiologi";
            captures.Add(new LabResultItemCapture(
                ast.Code,
                testDefId,
                testName,
                ast.Code,
                $"AST: {ast.Code}",
                captures.Count + 1,
                LabResultTypeEnum.Option,
                0m,
                "",
                ast.Value,
                "",
                "",
                "",
                false,
                !string.IsNullOrWhiteSpace(ast.Value),
                ast.FlagOverride,
                NormalizeCode(ast.LoincCode),
                ParseLoincScale(ast.LoincScale),
                NormalizeCode(ast.ResultTerminologyCode)));
        }

        if (isClinicalPathology && captures.Count(c => c.IsValueFilled) == 0)
            throw new InvalidOperationException(
                "LAB_PARTIAL_MIN_ONE_VALUE_REQUIRED: Minimal satu parameter hasil laboratorium harus diisi.");

        return captures;
    }

    private static IReadOnlyList<LabResultItemCapture> BuildCapturesFromExplicitItems(
        IReadOnlyList<LabResultScaffoldLine> scaffold,
        List<LabResultRecordItemInputDto> explicitList,
        bool isClinicalPathology,
        bool isPaOrMicroScaffold)
    {
        var scaffoldComponentIds = scaffold
            .Select(x => x.ComponentId)
            .ToHashSet(StringComparer.Ordinal);
        var scaffoldComponentCodes = scaffold
            .Where(x => !string.IsNullOrWhiteSpace(x.ComponentCode))
            .Select(x => x.ComponentCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var captures = new List<LabResultItemCapture>();
        var matchedIndices = new HashSet<int>();

        foreach (var line in scaffold)
        {
            // 1. First priority: match by (TestId, ComponentCode) or (TestId, ComponentId)
            var matchIndex = -1;
            for (var i = 0; i < explicitList.Count; i++)
            {
                if (matchedIndices.Contains(i)) continue;

                var exp = explicitList[i];
                var expTestId = exp.TestId?.Trim();
                var expCode = exp.ComponentCode?.Trim();

                if (!string.IsNullOrWhiteSpace(expTestId) &&
                    expTestId.Equals(line.TestDefinitionId, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(expCode) &&
                        (expCode.Equals(line.ComponentCode, StringComparison.OrdinalIgnoreCase) ||
                         expCode.Equals(line.ComponentId, StringComparison.OrdinalIgnoreCase)))
                    {
                        matchIndex = i;
                        break;
                    }
                }
            }

            // 2. Second priority: fallback match by ComponentCode or ComponentId without TestId constraint
            if (matchIndex == -1)
            {
                for (var i = 0; i < explicitList.Count; i++)
                {
                    if (matchedIndices.Contains(i)) continue;

                    var exp = explicitList[i];
                    var expCode = exp.ComponentCode?.Trim();

                    if (!string.IsNullOrWhiteSpace(expCode) &&
                        (expCode.Equals(line.ComponentCode, StringComparison.OrdinalIgnoreCase) ||
                         expCode.Equals(line.ComponentId, StringComparison.OrdinalIgnoreCase)))
                    {
                        matchIndex = i;
                        break;
                    }
                }
            }

            if (matchIndex != -1)
            {
                matchedIndices.Add(matchIndex);
                var explicitItem = explicitList[matchIndex];

                var rawFallback = explicitItem.Value ?? explicitItem.OptionValue ?? explicitItem.NarrativeValue ?? explicitItem.TextValue ?? explicitItem.NumericValue?.ToString();
                var parsed = ParseValue(line.ResultType, rawFallback);

                var numeric = explicitItem.NumericValue ?? (line.ResultType == LabResultTypeEnum.Numeric ? parsed.Numeric : null);
                var text = explicitItem.TextValue ?? (line.ResultType == LabResultTypeEnum.Text ? parsed.Text : "");
                var option = explicitItem.OptionValue ?? (line.ResultType == LabResultTypeEnum.Option ? parsed.Option : "");
                var narrative = explicitItem.NarrativeValue ?? (line.ResultType == LabResultTypeEnum.Narrative ? parsed.Narrative : "");

                var isValueFilled = line.ResultType switch
                {
                    LabResultTypeEnum.Numeric => explicitItem.NumericValue.HasValue
                        || !string.IsNullOrWhiteSpace(explicitItem.Value)
                        || !string.IsNullOrWhiteSpace(explicitItem.TextValue),
                    LabResultTypeEnum.Text => !string.IsNullOrWhiteSpace(text),
                    LabResultTypeEnum.Option => !string.IsNullOrWhiteSpace(option),
                    LabResultTypeEnum.Narrative => !string.IsNullOrWhiteSpace(narrative),
                    _ => explicitItem.NumericValue.HasValue
                        || !string.IsNullOrWhiteSpace(text)
                        || !string.IsNullOrWhiteSpace(option)
                        || !string.IsNullOrWhiteSpace(narrative)
                };

                if (!isClinicalPathology && line.IsMandatory && !isValueFilled)
                    throw new InvalidOperationException($"LAB_MANDATORY_COMPONENT_MISSING: Mandatory component '{line.ComponentId}' has no value.");

                var loincCode = NormalizeCode(explicitItem.LoincCode) ?? line.LoincCode;
                var loincScale = ParseLoincScale(explicitItem.LoincScale) ?? line.LoincScale;
                var resultTerminologyCode = isValueFilled
                    ? ResolveItemTerminologyCode(loincScale, explicitItem.ResultTerminologyCode, line.Options, option, text, rawFallback)
                    : null;

                captures.Add(new LabResultItemCapture(
                    line.ComponentId,
                    !string.IsNullOrWhiteSpace(explicitItem.TestId) ? explicitItem.TestId : line.TestDefinitionId,
                    !string.IsNullOrWhiteSpace(explicitItem.TestName) ? explicitItem.TestName : line.LabTestName,
                    line.ComponentCode,
                    !string.IsNullOrWhiteSpace(explicitItem.ComponentName) ? explicitItem.ComponentName : line.ComponentName,
                    line.SequenceNo,
                    line.ResultType,
                    numeric ?? 0m,
                    text,
                    option,
                    narrative,
                    !string.IsNullOrWhiteSpace(explicitItem.Unit) ? explicitItem.Unit : line.Unit,
                    !string.IsNullOrWhiteSpace(explicitItem.ReferenceRangeText) ? explicitItem.ReferenceRangeText : line.ReferenceRangeText,
                    line.IsMandatory,
                    isValueFilled,
                    ParseFlagStatusOverride(explicitItem.FlagStatus),
                    loincCode,
                    loincScale,
                    resultTerminologyCode,
                    line.RefRangeLow,
                    line.RefRangeHigh,
                    line.CritLow,
                    line.CritHigh));
            }
            else
            {
                if (!isClinicalPathology && line.IsMandatory)
                    throw new InvalidOperationException($"LAB_MANDATORY_COMPONENT_MISSING: Mandatory component '{line.ComponentId}' has no value.");

                if (isPaOrMicroScaffold ||
                    line.ComponentCode.StartsWith("PA_", StringComparison.OrdinalIgnoreCase) ||
                    line.ComponentCode.StartsWith("MIC_", StringComparison.OrdinalIgnoreCase) ||
                    line.ComponentCode.Equals("REMARK", StringComparison.OrdinalIgnoreCase) ||
                    line.ComponentCode.Equals("GRAM_STN", StringComparison.OrdinalIgnoreCase) ||
                    line.ComponentId.Equals("MLC000C", StringComparison.OrdinalIgnoreCase) ||
                    line.ComponentId.Equals("MLC00A2", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                captures.Add(new LabResultItemCapture(
                    line.ComponentId,
                    line.TestDefinitionId,
                    line.LabTestName,
                    line.ComponentCode,
                    line.ComponentName,
                    line.SequenceNo,
                    line.ResultType,
                    0,
                    "",
                    "",
                    "",
                    line.Unit,
                    line.ReferenceRangeText,
                    line.IsMandatory,
                    IsValueFilled: false,
                    LoincCode: line.LoincCode,
                    LoincScale: line.LoincScale,
                    RefRangeLow: line.RefRangeLow,
                    RefRangeHigh: line.RefRangeHigh,
                    CritLow: line.CritLow,
                    CritHigh: line.CritHigh));
            }
        }

        for (var i = 0; i < explicitList.Count; i++)
        {
            if (matchedIndices.Contains(i))
                continue;

            var item = explicitList[i];
            var code = item.ComponentCode?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(code))
                continue;

            var isDynamic = code.StartsWith("AST_", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("AST", StringComparison.OrdinalIgnoreCase);

            if (!isDynamic && !scaffoldComponentCodes.Contains(code) && !scaffoldComponentIds.Contains(code))
                throw new InvalidOperationException($"LAB_RESULT_UNKNOWN_LINE: ComponentId '{code}' is not on the server scaffold.");

            var resultType = item.ResultType.HasValue && Enum.IsDefined(typeof(LabResultTypeEnum), item.ResultType.Value)
                ? (LabResultTypeEnum)item.ResultType.Value
                : LabResultTypeEnum.Option;

            captures.Add(new LabResultItemCapture(
                ComponentId: code,
                TestId: item.TestId ?? (scaffold.FirstOrDefault()?.TestDefinitionId ?? "MIC-01"),
                TestName: item.TestName ?? (scaffold.FirstOrDefault()?.LabTestName ?? "Mikrobiologi"),
                ComponentCode: code,
                ComponentName: item.ComponentName ?? code,
                SequenceNo: captures.Count + 1,
                ResultType: resultType,
                NumericValue: item.NumericValue ?? 0m,
                TextValue: item.TextValue ?? "",
                OptionValue: item.OptionValue ?? "",
                NarrativeValue: item.NarrativeValue ?? "",
                Unit: item.Unit ?? "",
                ReferenceRangeText: item.ReferenceRangeText ?? "",
                IsMandatory: false,
                IsValueFilled: item.NumericValue.HasValue
                    || !string.IsNullOrWhiteSpace(item.TextValue)
                    || !string.IsNullOrWhiteSpace(item.OptionValue)
                    || !string.IsNullOrWhiteSpace(item.NarrativeValue)
                    || !string.IsNullOrWhiteSpace(item.Value),
                FlagStatusOverride: ParseFlagStatusOverride(item.FlagStatus),
                LoincCode: NormalizeCode(item.LoincCode),
                LoincScale: ParseLoincScale(item.LoincScale),
                ResultTerminologyCode: NormalizeCode(item.ResultTerminologyCode)));
        }

        if (isClinicalPathology && captures.Count(c => c.IsValueFilled) == 0)
            throw new InvalidOperationException(
                "LAB_PARTIAL_MIN_ONE_VALUE_REQUIRED: Minimal satu parameter hasil laboratorium harus diisi.");

        return captures;
    }

    public IReadOnlyList<LabResultItemModel> BuildStructureOnlyItems(
        IReadOnlyList<LabResultScaffoldLine> scaffold)
    {
        ArgumentNullException.ThrowIfNull(scaffold);

        var itemNo = 1;
        return scaffold.Select(line => new LabResultItemModel(
            itemNo++,
            line.ComponentId,
            line.TestDefinitionId,
            line.LabTestName,
            line.ComponentCode,
            line.ComponentName,
            line.SequenceNo,
            line.ResultType,
            0,
            "",
            "",
            "",
            line.Unit,
            line.ReferenceRangeText,
            line.IsMandatory,
            LabResultFlagEnum.Normal,
            IsValueFilled: false,
            LoincCode: line.LoincCode,
            LoincScale: line.LoincScale)).ToList();
    }

    private (string? LoincCode, LoincScaleEnum? LoincScale, IReadOnlyList<LabComponentOptionModel>? Options) ResolveComponentTerminology(
        Dictionary<string, LabComponentMasterModel?> cache,
        string componentId,
        string componentCode,
        string? orderLoincCode,
        LoincScaleEnum? orderLoincScale)
    {
        LabComponentMasterModel? master = null;
        if (_componentMasterRepo != null)
        {
            var cacheKey = !string.IsNullOrWhiteSpace(componentId) ? componentId : componentCode;
            if (!cache.TryGetValue(cacheKey, out master))
            {
                if (!string.IsNullOrWhiteSpace(componentId))
                {
                    var byId = _componentMasterRepo.LoadEntity(LabComponentMasterModel.Key(componentId));
                    if (byId.HasValue)
                        master = byId.Value;
                }

                if (master == null && !string.IsNullOrWhiteSpace(componentCode))
                {
                    var byCode = _componentMasterRepo.LoadByComponentCode(componentCode);
                    if (byCode.HasValue)
                        master = byCode.Value;
                }

                cache[cacheKey] = master;
            }
        }

        var loincCode = NormalizeCode(orderLoincCode) ?? NormalizeCode(master?.LoincCode);
        var loincScale = orderLoincScale ?? master?.LoincScale;
        var options = master?.Options.Where(o => o.IsActive).ToList();
        return (loincCode, loincScale, options is { Count: > 0 } ? options : null);
    }

    private string? ResolveItemSnomedSpecimenCode(
        Dictionary<string, string?> cache,
        LabOrderItemModel? item)
    {
        if (item is null)
            return null;

        var direct = NormalizeCode(item.SnomedSpecimenCode);
        if (direct is not null)
            return direct;

        var cacheKey = !string.IsNullOrWhiteSpace(item.SpecimenId)
            ? $"SPM:{item.SpecimenId.Trim()}"
            : !string.IsNullOrWhiteSpace(item.TestDefinitionId)
                ? $"LTD:{item.TestDefinitionId.Trim()}"
                : string.Empty;

        if (string.IsNullOrEmpty(cacheKey))
            return null;

        if (cache.TryGetValue(cacheKey, out var cached))
            return cached;

        string? resolved = null;
        if (!string.IsNullOrWhiteSpace(item.SpecimenId) && _specimenMasterRepo is not null)
        {
            resolved = _specimenMasterRepo.LoadEntity(LabSpecimenMasterModel.Key(item.SpecimenId.Trim()))
                .Match(onSome: s => NormalizeCode(s.SnomedCode), onNone: () => null);
        }

        if (resolved is null && !string.IsNullOrWhiteSpace(item.TestDefinitionId) && _testDefinitionRepo is not null)
        {
            var def = _testDefinitionRepo.LoadEntity(LabTestDefinitionModel.Key(item.TestDefinitionId.Trim()));
            if (def.HasValue)
            {
                resolved = NormalizeCode(def.Value.SnomedSpecimenCode);
                if (resolved is null && !string.IsNullOrWhiteSpace(def.Value.SpecimenId) && _specimenMasterRepo is not null)
                {
                    resolved = _specimenMasterRepo.LoadEntity(LabSpecimenMasterModel.Key(def.Value.SpecimenId.Trim()))
                        .Match(onSome: s => NormalizeCode(s.SnomedCode), onNone: () => null);
                }
            }
        }

        cache[cacheKey] = resolved;
        return resolved;
    }

    private static string? ResolveItemTerminologyCode(
        LoincScaleEnum? loincScale,
        string? explicitCode,
        IReadOnlyList<LabComponentOptionModel>? options,
        string? optionValue,
        string? textValue,
        string? rawValue)
    {
        var manual = NormalizeCode(explicitCode);
        if (manual != null)
            return manual;

        if (loincScale == LoincScaleEnum.Narrative)
            return null;

        if ((loincScale == LoincScaleEnum.Nominal || loincScale == LoincScaleEnum.Ordinal) && options is { Count: > 0 })
        {
            var candidate = !string.IsNullOrWhiteSpace(optionValue)
                ? optionValue.Trim()
                : !string.IsNullOrWhiteSpace(textValue)
                    ? textValue.Trim()
                    : rawValue?.Trim() ?? string.Empty;

            if (candidate.Length > 0)
            {
                var matched = options.FirstOrDefault(o =>
                    o.IsActive &&
                    (string.Equals(o.OptionValue, candidate, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(o.OptionLabel, candidate, StringComparison.OrdinalIgnoreCase)));
                if (matched != null && !string.IsNullOrWhiteSpace(matched.TerminologyCode))
                    return matched.TerminologyCode.Trim();
            }
        }

        return null;
    }

    private static string? NormalizeCode(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static LoincScaleEnum? ParseLoincScale(string? loincScale)
        => Enum.TryParse<LoincScaleEnum>(loincScale, ignoreCase: true, out var parsed) && Enum.IsDefined(typeof(LoincScaleEnum), parsed)
            ? parsed
            : null;

    private static (decimal Numeric, string Text, string Option, string Narrative) ParseValue(
        LabResultTypeEnum resultType,
        string? rawValue)
    {
        var value = rawValue?.Trim() ?? string.Empty;

        return resultType switch
        {
            LabResultTypeEnum.Numeric => ParseNumeric(value),
            LabResultTypeEnum.Text => (0, Truncate(value, 500), "", ""),
            LabResultTypeEnum.Option => (0, "", Truncate(value, 200), ""),
            LabResultTypeEnum.Narrative => (0, "", "", Truncate(value, 4000)),
            _ => throw new ArgumentException($"Unsupported ResultType '{resultType}'.")
        };
    }

    private static (decimal Numeric, string Text, string Option, string Narrative) ParseNumeric(string value)
    {
        if (value.Length == 0)
            return (0, "", "", "");

        if (!decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var numeric))
            throw new ArgumentException($"Invalid numeric result value '{value}'.");

        return (numeric, "", "", "");
    }

    private static LabResultFlagEnum? ParseFlagStatusOverride(int? flagStatus)
        => flagStatus.HasValue && Enum.IsDefined(typeof(LabResultFlagEnum), flagStatus.Value)
            ? (LabResultFlagEnum)flagStatus.Value
            : null;

    private static string Truncate(string text, int maxLen)
        => text.Length <= maxLen ? text : text[..maxLen];
}
