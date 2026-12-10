using System.Globalization;
using System.Text.Json;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;

namespace Bilreg.Application.LabContext.LabResultFeature;

/// <summary>
/// Builds and serializes <see cref="EmrLabelGenPayload"/> across PK, PA, and MICRO
/// laboratory disciplines based on <see cref="LaboratoryServiceType"/>.
/// </summary>
public class LabEmrLabelPayloadBuilder : ILabEmrLabelPayloadBuilder
{
    private const string DisciplinePk = "PK";
    private const string DisciplinePa = "PA";
    private const string DisciplineMicro = "MICRO";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private static readonly HashSet<string> StandardMicroCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "MIC_DIRECT_SMEAR",
        "MIC_GROWTH_STATUS",
        "MIC_COLONY_COUNT",
        "MIC_ISOLATED_ORGANISM",
        "MIC_CONCLUSION",
        "MIC_RECOMMENDATION"
    };

    public EmrLabelGenPayload Build(LabOrderModel order, LabResultDocumentModel result)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(result);

        var discipline = ResolveDiscipline(order.ServiceType);
        var labelTypeId = ResolveLabelTypeId(order.ServiceType);
        var regId = !string.IsNullOrWhiteSpace(order.ExecutionRegId)
            ? order.ExecutionRegId
            : order.Patient.RegId;
        var tglJamHasil = ResolveTglJamHasil(result);

        var pkItems = order.ServiceType == LaboratoryServiceType.ClinicalPathology
            ? BuildPkItems(order, result)
            : [];

        var paPayload = order.ServiceType == LaboratoryServiceType.AnatomicalPathology
            ? BuildPaPayload(order, result)
            : null;

        var microPayload = order.ServiceType == LaboratoryServiceType.Microbiology
            ? BuildMicroPayload(order, result)
            : null;

        var syncPayload = new LabEmrLabelSyncPayload
        {
            ReffId = order.BillingTindakanId ?? string.Empty,
            RegId = regId ?? string.Empty,
            PasienId = order.Patient.PatientId ?? string.Empty,
            PasienName = order.Patient.PatientName ?? string.Empty,
            OrderId = order.OrderId ?? string.Empty,
            OrderNo = order.OrderNo ?? string.Empty,
            ResultDocumentId = result.ResultDocumentId ?? string.Empty,
            VersionNo = result.VersionNo,
            Discipline = discipline,
            TglJamHasil = tglJamHasil,
            DokterPerujukId = order.DokterPerujukId ?? string.Empty,
            DokterPerujukName = order.DokterPerujukName ?? string.Empty,
            LayananPerujukId = order.LayananPerujukId ?? string.Empty,
            LayananPerujukName = order.LayananPerujukName ?? string.Empty,
            VerifiedUserId = result.VerifiedUserId ?? string.Empty,
            VerifiedUserName = result.VerifiedUserId ?? string.Empty,
            IsVerified = result.ResultStatus is LabResultStatusEnum.Verified or LabResultStatusEnum.Released,
            ExpertiseNote = result.ExpertiseNote ?? string.Empty,
            CriticalNote = result.CriticalNote ?? string.Empty,
            PkItems = pkItems,
            PaPayload = paPayload,
            MicroPayload = microPayload
        };

        var userrId = !string.IsNullOrWhiteSpace(result.VerifiedUserId)
            ? result.VerifiedUserId
            : (!string.IsNullOrWhiteSpace(result.RecordedUserId) ? result.RecordedUserId : "LabSystem");

        return new EmrLabelGenPayload
        {
            RegId = regId ?? string.Empty,
            ReffId = order.BillingTindakanId ?? string.Empty,
            LabelTypeId = labelTypeId,
            TglJam = tglJamHasil.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            Keterangan = BuildKeterangan(order),
            UserrId = userrId,
            Content = new EmrLabelContentPayload
            {
                ContentType = "json",
                Value = syncPayload
            }
        };
    }

    public string BuildJson(LabOrderModel order, LabResultDocumentModel result)
    {
        var payload = Build(order, result);
        return Serialize(payload);
    }

    public string Serialize(EmrLabelGenPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static string ResolveLabelTypeId(LaboratoryServiceType serviceType)
        => serviceType switch
        {
            LaboratoryServiceType.ClinicalPathology => EmrLabelTypeEnum.LabResult.ToCode(),
            LaboratoryServiceType.AnatomicalPathology => EmrLabelTypeEnum.PaResult.ToCode(),
            LaboratoryServiceType.Microbiology => EmrLabelTypeEnum.MicrobiologyResult.ToCode(),
            _ => throw new ArgumentOutOfRangeException(
                nameof(serviceType),
                serviceType,
                $"Unsupported LaboratoryServiceType '{serviceType}'.")
        };

    private static string BuildKeterangan(LabOrderModel order)
    {
        var testNames = order.Items
            .Select(x => x.LabTestName?.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (testNames.Count == 0)
            return order.OrderNo ?? string.Empty;

        var summary = string.Join(", ", testNames);
        return string.IsNullOrWhiteSpace(order.OrderNo)
            ? summary
            : $"{order.OrderNo} - {summary}";
    }

    private static string ResolveDiscipline(LaboratoryServiceType serviceType)
        => serviceType switch
        {
            LaboratoryServiceType.ClinicalPathology => DisciplinePk,
            LaboratoryServiceType.AnatomicalPathology => DisciplinePa,
            LaboratoryServiceType.Microbiology => DisciplineMicro,
            _ => throw new ArgumentOutOfRangeException(
                nameof(serviceType),
                serviceType,
                $"Unsupported LaboratoryServiceType '{serviceType}'.")
        };

    private static DateTime ResolveTglJamHasil(LabResultDocumentModel result)
    {
        if (IsValidTimestamp(result.VerifiedDate))
            return result.VerifiedDate;

        if (IsValidTimestamp(result.RecordedDate))
            return result.RecordedDate;

        return result.AuditTrail.Created.Timestamp;
    }

    private static bool IsValidTimestamp(DateTime timestamp)
        => timestamp != default && timestamp.Year < 3000;

    private static IReadOnlyList<LabEmrLabelPkItemPayload> BuildPkItems(
        LabOrderModel order,
        LabResultDocumentModel result)
    {
        var list = new List<LabEmrLabelPkItemPayload>(result.Items.Count);
        var validatorName = result.VerifiedUserId ?? string.Empty;

        foreach (var item in result.Items.OrderBy(x => x.ItemNo).ThenBy(x => x.SequenceNo))
        {
            var orderItem = order.Items.FirstOrDefault(oi =>
                (!string.IsNullOrWhiteSpace(item.TestId) && oi.TestDefinitionId == item.TestId) ||
                oi.LabTestName.Equals(item.TestName, StringComparison.OrdinalIgnoreCase));

            var testName = !string.IsNullOrWhiteSpace(item.ComponentName)
                ? item.ComponentName
                : item.TestName;

            var testId = !string.IsNullOrWhiteSpace(item.TestId)
                ? item.TestId
                : item.ComponentId;

            var isPending = !item.IsValueFilled;

            list.Add(new LabEmrLabelPkItemPayload
            {
                TestDepartement = orderItem?.DisciplineName ?? string.Empty,
                TestGroup = orderItem?.TestGroupName ?? string.Empty,
                TestId = testId ?? string.Empty,
                TestName = testName ?? string.Empty,
                ComponentId = item.ComponentId ?? string.Empty,
                ComponentCode = item.ComponentCode ?? string.Empty,
                ComponentName = item.ComponentName ?? string.Empty,
                ResultValue = isPending ? "Hasil Menyusul" : ExtractDisplayValue(item),
                Unit = item.Unit ?? string.Empty,
                ReferenceRange = item.ReferenceRangeText ?? string.Empty,
                Flag = isPending ? string.Empty : MapFlag(item.FlagStatus, item.ResultType),
                Note = !isPending && item.FlagStatus == LabResultFlagEnum.Critical ? "KRITIS" : string.Empty,
                Method = string.Empty,
                ValidatorName = validatorName,
                IsPending = isPending
            });
        }

        return list;
    }

    private static LabEmrLabelPaPayload BuildPaPayload(
        LabOrderModel order,
        LabResultDocumentModel result)
    {
        var items = result.Items;
        var primaryOrderItem = order.Items.FirstOrDefault();

        var caseNumber = FindValue(items, "PA_REG_NO", "Nomor Registrasi PA", "No. Reg PA", "No Reg PA");
        var slideNo = FindValue(items, "PA_SLIDE_NO", "Nomor Sediaan / Slide", "No. Sediaan", "No Slide");
        var specimenSite = FindValue(items, "PA_SPECIMEN_SITE", "Asal / Lokasi Jaringan", "Lokasi Jaringan", "Topografi");
        if (string.IsNullOrWhiteSpace(specimenSite))
            specimenSite = primaryOrderItem?.SpecimenType ?? string.Empty;

        var adequacy = FindValue(items, "PA_SPECIMEN_ADEQUACY", "Kecukupan Sediaan (Adekuasi)", "Kecukupan Sediaan", "Adekuasi");
        var macroscopic = FindValue(items, "PA_MACROSCOPIC", "Pemeriksaan Makroskopis", "Makroskopis");
        var microscopic = FindValue(items, "PA_MICROSCOPIC", "Pemeriksaan Mikroskopis", "Mikroskopis");
        var conclusion = FindValue(items, "PA_CONCLUSION", "Kesimpulan / Diagnosis Patologi", "Diagnosis Patologi", "Kesimpulan");
        if (string.IsNullOrWhiteSpace(conclusion))
            conclusion = result.ExpertiseNote ?? string.Empty;

        var recommendation = FindValue(items, "PA_RECOMMENDATION", "Rekomendasi Klinis", "Rekomendasi / Saran", "Rekomendasi", "Saran");
        var snomed = FindValue(items, "PA_SNOMED", "Kode Morfologi (ICD-O / SNOMED)", "Kode Morfologi", "SNOMED", "ICD-O");

        var receivedDate = !order.CollectionInfo.IsEmpty && IsValidTimestamp(order.CollectionInfo.CollectedDate)
            ? order.CollectionInfo.CollectedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : string.Empty;

        var examDate = IsValidTimestamp(result.RecordedDate)
            ? result.RecordedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : string.Empty;

        var completedDate = IsValidTimestamp(result.VerifiedDate)
            ? result.VerifiedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : string.Empty;

        return new LabEmrLabelPaPayload
        {
            CaseNumber = caseNumber,
            SlideNo = slideNo,
            SpecimenSite = specimenSite,
            SpecimenAdequacy = adequacy,
            ClinicalDiagnosis = order.ClinicalNote ?? string.Empty,
            ProcedureType = primaryOrderItem?.LabTestName ?? string.Empty,
            Macroscopic = macroscopic,
            Microscopic = microscopic,
            Conclusion = conclusion,
            Recommendation = recommendation,
            ReceivedDate = receivedDate,
            ExamDate = examDate,
            CompletedDate = completedDate,
            CancerRegistry = false,
            IcdOTopography = string.Empty,
            IcdOMorphology = snomed,
            CancerModule = string.Empty
        };
    }

    private static LabEmrLabelMicroPayload BuildMicroPayload(
        LabOrderModel order,
        LabResultDocumentModel result)
    {
        var items = result.Items;
        var specimen = order.Items.FirstOrDefault()?.SpecimenType ?? string.Empty;

        var directSmearItem = FindItem(items, "MIC_DIRECT_SMEAR", "Pemeriksaan Mikroskopis Langsung", "Sediaan Langsung", "Pewarnaan Gram", "Gram Stain", "Direct Smear");
        var growthStatusText = FindValue(items, "MIC_GROWTH_STATUS", "Pertumbuhan Kuman", "Status Pertumbuhan", "Growth Status", "Kultur Kuman");
        var colonyCountItem = FindItem(items, "MIC_COLONY_COUNT", "Hitung Koloni", "Jumlah Koloni", "Colony Count");
        var isolatedOrganism = FindValue(items, "MIC_ISOLATED_ORGANISM", "Organisme yang Ditemukan", "Organisme yang Diisolasi", "Mikroorganisme", "Isolat Kuman", "Isolated Organism");
        var conclusionItem = FindValue(items, "MIC_CONCLUSION", "Kesimpulan Mikrobiologi", "Kesimpulan");
        var recommendationItem = FindValue(items, "MIC_RECOMMENDATION", "Rekomendasi", "Saran");

        var observations = new List<LabEmrLabelMicroObservationPayload>();
        if (directSmearItem is not null)
        {
            var smearVal = ExtractDisplayValue(directSmearItem);
            if (!string.IsNullOrWhiteSpace(smearVal))
            {
                observations.Add(new LabEmrLabelMicroObservationPayload(
                    "Pemeriksaan Mikroskopis Langsung",
                    smearVal.Trim(),
                    NullIfWhiteSpace(directSmearItem.Unit),
                    NullIfWhiteSpace(directSmearItem.ReferenceRangeText)));
            }
        }

        if (colonyCountItem is not null)
        {
            var colonyVal = ExtractDisplayValue(colonyCountItem);
            if (!string.IsNullOrWhiteSpace(colonyVal))
            {
                observations.Add(new LabEmrLabelMicroObservationPayload(
                    "Hitung Koloni",
                    colonyVal.Trim(),
                    NullIfWhiteSpace(colonyCountItem.Unit),
                    NullIfWhiteSpace(colonyCountItem.ReferenceRangeText)));
            }
        }

        foreach (var item in items)
        {
            if (IsStandardMicroItem(item) || IsAstItem(item))
                continue;

            var val = ExtractDisplayValue(item);
            if (string.IsNullOrWhiteSpace(val))
                continue;

            var name = !string.IsNullOrWhiteSpace(item.ComponentName) ? item.ComponentName : item.TestName;
            observations.Add(new LabEmrLabelMicroObservationPayload(
                name,
                val.Trim(),
                NullIfWhiteSpace(item.Unit),
                NullIfWhiteSpace(item.ReferenceRangeText)));
        }

        var astList = ExtractAstRows(items);
        var isGrowth = ResolveIsGrowth(growthStatusText, isolatedOrganism, astList.Count);

        var isolates = new List<LabEmrLabelMicroIsolatePayload>();
        var hasOrganism = !string.IsNullOrWhiteSpace(isolatedOrganism) && !isolatedOrganism.Equals("-", StringComparison.OrdinalIgnoreCase);
        if (hasOrganism || astList.Count > 0)
        {
            var identifications = hasOrganism
                ? new List<LabEmrLabelMicroIdentificationPayload> { new(isolatedOrganism) }
                : new List<LabEmrLabelMicroIdentificationPayload>();

            isolates.Add(new LabEmrLabelMicroIsolatePayload(
                IsolateId: "ISO-1",
                BacteriaGramClassification: null,
                Identifications: identifications,
                AntibioticSusceptibilities: astList));
        }

        var culture = new LabEmrLabelMicroCulturePayload(
            GrowthStatus: isGrowth ? "Growth" : "NoGrowth",
            GrowthDescription: !string.IsNullOrWhiteSpace(growthStatusText)
                ? growthStatusText
                : (isGrowth ? "Ada Pertumbuhan Kuman" : "Tidak Ada Pertumbuhan Kuman (Steril)"),
            Method: null,
            Isolates: isolates);

        var conclusion = !string.IsNullOrWhiteSpace(conclusionItem)
            ? conclusionItem
            : NullIfWhiteSpace(result.ExpertiseNote);

        return new LabEmrLabelMicroPayload
        {
            Specimen = specimen,
            Observations = observations,
            Culture = culture,
            Conclusion = conclusion,
            Recommendation = NullIfWhiteSpace(recommendationItem)
        };
    }

    private static bool ResolveIsGrowth(string growthStatus, string isolatedOrganism, int astCount)
    {
        if (!string.IsNullOrWhiteSpace(growthStatus) && (
            growthStatus.Contains("Tidak Ada Pertumbuhan", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Contains("Steril", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Contains("No Growth", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Contains("NoGrowth", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Contains("Negatif", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(isolatedOrganism) && !isolatedOrganism.Equals("-", StringComparison.OrdinalIgnoreCase))
            return true;

        if (astCount > 0)
            return true;

        if (!string.IsNullOrWhiteSpace(growthStatus) && (
            growthStatus.Contains("Ada Pertumbuhan", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Contains("Positif", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Contains("Tumbuh", StringComparison.OrdinalIgnoreCase) ||
            growthStatus.Equals("Growth", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    private static List<LabEmrLabelMicroAntibioticSusceptibilityPayload> ExtractAstRows(
        IReadOnlyList<LabResultItemModel> items)
    {
        var rows = new List<LabEmrLabelMicroAntibioticSusceptibilityPayload>();

        foreach (var item in items)
        {
            if (!IsAstItem(item))
                continue;

            var antibiotic = ExtractAntibioticName(item);
            if (string.IsNullOrWhiteSpace(antibiotic))
                continue;

            var display = ExtractDisplayValue(item);
            var rawMic = !string.IsNullOrWhiteSpace(item.TextValue)
                ? item.TextValue.Trim()
                : (!string.IsNullOrWhiteSpace(display) && !IsSensitivityCode(display)
                    ? (string.IsNullOrWhiteSpace(item.Unit) ? display : $"{display} {item.Unit}").Trim()
                    : (!string.IsNullOrWhiteSpace(item.ReferenceRangeText)
                        ? item.ReferenceRangeText.Trim()
                        : (!string.IsNullOrWhiteSpace(item.NarrativeValue) ? item.NarrativeValue.Trim() : "-")));

            var interpretation = !string.IsNullOrWhiteSpace(item.OptionValue)
                ? item.OptionValue.Trim()
                : (!string.IsNullOrWhiteSpace(display) && IsSensitivityCode(display)
                    ? display.Trim()
                    : (!string.IsNullOrWhiteSpace(display) ? display.Trim() : "-"));

            rows.Add(new LabEmrLabelMicroAntibioticSusceptibilityPayload(
                AntibioticName: antibiotic,
                AntibioticCode: NullIfWhiteSpace(item.ComponentCode),
                RawValue: rawMic,
                Interpretation: interpretation,
                ReferenceRange: NullIfWhiteSpace(item.ReferenceRangeText)));
        }

        return rows;
    }

    private static string ExtractAntibioticName(LabResultItemModel item)
    {
        if (!string.IsNullOrWhiteSpace(item.ComponentName))
            return StripAstPrefix(item.ComponentName);

        if (!string.IsNullOrWhiteSpace(item.TestName))
            return StripAstPrefix(item.TestName);

        if (!string.IsNullOrWhiteSpace(item.ComponentCode))
            return item.ComponentCode.StartsWith("AST_", StringComparison.OrdinalIgnoreCase)
                ? item.ComponentCode[4..].Trim()
                : item.ComponentCode.Trim();

        return string.Empty;
    }

    private static string StripAstPrefix(string text)
    {
        if (text.StartsWith("AST:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("AST_", StringComparison.OrdinalIgnoreCase))
        {
            return text[4..].Trim();
        }
        return text.Trim();
    }

    private static bool IsAstItem(LabResultItemModel item)
        => (!string.IsNullOrWhiteSpace(item.ComponentCode) && item.ComponentCode.StartsWith("AST", StringComparison.OrdinalIgnoreCase))
        || (!string.IsNullOrWhiteSpace(item.ComponentName) && (item.ComponentName.StartsWith("AST:", StringComparison.OrdinalIgnoreCase) || item.ComponentName.StartsWith("AST_", StringComparison.OrdinalIgnoreCase)))
        || (!string.IsNullOrWhiteSpace(item.TestName) && (item.TestName.StartsWith("AST:", StringComparison.OrdinalIgnoreCase) || item.TestName.StartsWith("AST_", StringComparison.OrdinalIgnoreCase)));

    private static bool IsStandardMicroItem(LabResultItemModel item)
        => StandardMicroCodes.Contains(item.ComponentCode)
        || StandardMicroCodes.Contains(item.ComponentName)
        || item.ComponentName.Equals("Pemeriksaan Mikroskopis Langsung", StringComparison.OrdinalIgnoreCase)
        || item.ComponentName.Equals("Pertumbuhan Kuman", StringComparison.OrdinalIgnoreCase)
        || item.ComponentName.Equals("Hitung Koloni", StringComparison.OrdinalIgnoreCase)
        || item.ComponentName.Equals("Organisme yang Ditemukan", StringComparison.OrdinalIgnoreCase)
        || item.ComponentName.Equals("Organisme yang Diisolasi", StringComparison.OrdinalIgnoreCase);

    private static bool IsSensitivityCode(string val)
    {
        var v = val.Trim();
        return v.Equals("S", StringComparison.OrdinalIgnoreCase)
            || v.Equals("I", StringComparison.OrdinalIgnoreCase)
            || v.Equals("R", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("S ", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("I ", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("R ", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("S (", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("I (", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("R (", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Sensitif", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Sensitive", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Intermediet", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Intermediate", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Resisten", StringComparison.OrdinalIgnoreCase)
            || v.Equals("Resistant", StringComparison.OrdinalIgnoreCase);
    }

    private static LabResultItemModel? FindItem(
        IReadOnlyList<LabResultItemModel> items,
        string code,
        params string[] alternateNames)
    {
        var byCode = items.FirstOrDefault(i =>
            !string.IsNullOrWhiteSpace(i.ComponentCode) &&
            i.ComponentCode.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (byCode is not null)
            return byCode;

        return items.FirstOrDefault(i =>
            alternateNames.Any(name =>
                (!string.IsNullOrWhiteSpace(i.ComponentName) && i.ComponentName.Equals(name, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(i.TestName) && i.TestName.Equals(name, StringComparison.OrdinalIgnoreCase))));
    }

    private static string FindValue(
        IReadOnlyList<LabResultItemModel> items,
        string code,
        params string[] alternateNames)
    {
        var item = FindItem(items, code, alternateNames);
        return item is null ? string.Empty : ExtractDisplayValue(item).Trim();
    }

    private static string ExtractDisplayValue(LabResultItemModel item)
    {
        return item.ResultType switch
        {
            LabResultTypeEnum.Numeric => item.NumericValue == 0m && !string.IsNullOrWhiteSpace(item.TextValue)
                ? item.TextValue
                : item.NumericValue.ToString("G29", CultureInfo.InvariantCulture),
            LabResultTypeEnum.Text => item.TextValue ?? string.Empty,
            LabResultTypeEnum.Option => item.OptionValue ?? string.Empty,
            LabResultTypeEnum.Narrative => item.NarrativeValue ?? string.Empty,
            _ => item.TextValue ?? string.Empty
        };
    }

    private static string MapFlag(LabResultFlagEnum flag, LabResultTypeEnum resultType)
        => flag switch
        {
            LabResultFlagEnum.Low => resultType != LabResultTypeEnum.Numeric ? "*" : "L",
            LabResultFlagEnum.High => resultType != LabResultTypeEnum.Numeric ? "*" : "H",
            LabResultFlagEnum.Critical => "CR",
            _ => string.Empty
        };

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
