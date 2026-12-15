using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.LabContext.ConfigFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.LabContext.ConfigFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.Param;
using MediatR;
using Microsoft.Extensions.Options;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultPdfQuery(string OrderId) : IRequest<LabResultPdfFile>;

public record LabResultPdfFile(byte[] Content, string FileName, string ContentType);

public record LabResultPdfView(
    string HospitalName,
    string OrderNo,
    string OrderId,
    string RegId,
    string PatientId,
    string PatientName,
    DateTime BirthDate,
    string Gender,
    int AgeAtOrder,
    int VersionNo,
    int ResultStatus,
    string ResultStatusLabel,
    DateTime VerifiedDate,
    string VerifiedUserId,
    string AmendmentReason,
    int PreviousVersionNo,
    IEnumerable<LabResultPdfItemView> Items,
    string ExpertiseNote = "",
    string CriticalNote = "",
    LaboratoryServiceType ServiceType = LaboratoryServiceType.ClinicalPathology,
    string DokterPerujukName = "",
    string LayananPerujukName = "",
    string HospitalAddress = "",
    string HospitalCity = "",
    string HospitalPhone = "",
    string HospitalEmail = "",
    string HeaderImageUrl = "",
    string FooterImageUrl = "",
    string SigneeType = "dokter-lab",
    string RecordedUserId = "",
    string DefaultDokterLabName = "");

public record LabResultPdfItemView(
    string TestName,
    string ComponentName,
    string DisplayValue,
    string Unit,
    string ReferenceRangeText,
    string FlagLabel,
    string DisciplineName = "",
    string TestGroupName = "",
    string ComponentCode = "",
    LabResultTypeEnum ResultType = LabResultTypeEnum.Numeric,
    string NarrativeValue = "",
    string OptionValue = "",
    string TextValue = "",
    bool IsPending = false);

public class LabResultPdfHandler : IRequestHandler<LabResultPdfQuery, LabResultPdfFile>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;
    private readonly ILabResultPdfRenderer _pdfRenderer;
    private readonly LabResultPdfOptions _pdfOptions;
    private readonly IGetHospitalProfileService _hospitalProfileService;
    private readonly ILabConfigRepo _labConfigRepo;
    private readonly IPpaRepo _ppaRepo;

    public LabResultPdfHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ILabResultPdfRenderer pdfRenderer,
        IOptions<LabResultPdfOptions> pdfOptions,
        IGetHospitalProfileService hospitalProfileService,
        ILabConfigRepo labConfigRepo,
        IPpaRepo ppaRepo)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
        _pdfRenderer = pdfRenderer;
        _pdfOptions = pdfOptions.Value;
        _hospitalProfileService = hospitalProfileService;
        _labConfigRepo = labConfigRepo;
        _ppaRepo = ppaRepo;
    }

    public Task<LabResultPdfFile> Handle(LabResultPdfQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));

        var order = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        var result = _labResultDocumentRepo.LoadByOrderId(request.OrderId)
            .GetValueOrThrow($"LabResultDocument untuk order '{request.OrderId}' tidak ditemukan.");

        var view = MapToPdfView(order, result);
        var bytes = _pdfRenderer.Render(view);
        var fileName = string.IsNullOrWhiteSpace(order.OrderNo)
            ? $"{request.OrderId}.pdf"
            : $"{order.OrderNo}.pdf";

        return Task.FromResult(new LabResultPdfFile(bytes, fileName, "application/pdf"));
    }

    private LabResultPdfView MapToPdfView(LabOrderModel order, LabResultDocumentModel result)
    {
        var statusLabel = result.ResultStatus switch
        {
            LabResultStatusEnum.Draft => "Draft",
            LabResultStatusEnum.Recorded => "Recorded (belum diverifikasi)",
            LabResultStatusEnum.Verified => "Verified",
            LabResultStatusEnum.Released => "Released",
            LabResultStatusEnum.Amended => "Amended (tidak aktif)",
            _ => result.ResultStatus.ToString()
        };

        var previousVersionNo = result.VersionNo > 1 ? result.VersionNo - 1 : 0;

        var items = result.Items.Select(item =>
        {
            var orderItem = order.Items.FirstOrDefault(oi =>
                (!string.IsNullOrWhiteSpace(item.TestId) && oi.TestDefinitionId == item.TestId) ||
                oi.LabTestName.Equals(item.TestName, StringComparison.OrdinalIgnoreCase));

            var disciplineName = orderItem?.DisciplineName ?? string.Empty;
            var testGroupName = orderItem?.TestGroupName ?? string.Empty;

            return MapItem(item, disciplineName, testGroupName);
        }).ToList();

        var profile = _hospitalProfileService.Execute();
        var hospitalName = !string.IsNullOrWhiteSpace(profile?.NamaRs)
            ? profile.NamaRs
            : _pdfOptions.HospitalName;

        var headerImageUrl = GetFirstConfigValue(LabConfigKeys.PrintHeaderImageUrl);
        var footerImageUrl = GetFirstConfigValue(LabConfigKeys.PrintFooterImageUrl);
        var rawSigneeType = GetFirstConfigValue(LabConfigKeys.PrintSigneeType);
        var signeeType = string.Equals(rawSigneeType, "petugas-entry", StringComparison.OrdinalIgnoreCase)
            ? "petugas-entry"
            : "dokter-lab";
        var defaultDokterLabName = GetFirstConfigValue(LabConfigKeys.PrintDefaultDokterLab);

        return new LabResultPdfView(
            HospitalName: hospitalName,
            OrderNo: order.OrderNo,
            OrderId: order.OrderId,
            RegId: order.Patient.RegId,
            PatientId: order.Patient.PatientId,
            PatientName: order.Patient.PatientName,
            BirthDate: order.Patient.BirthDate,
            Gender: order.Patient.Gender,
            AgeAtOrder: order.Patient.AgeAtOrder,
            VersionNo: result.VersionNo,
            ResultStatus: (int)result.ResultStatus,
            ResultStatusLabel: statusLabel,
            VerifiedDate: result.VerifiedDate,
            VerifiedUserId: ResolvePegName(result.VerifiedUserId),
            AmendmentReason: result.AmendmentReason,
            PreviousVersionNo: previousVersionNo,
            Items: items,
            ExpertiseNote: result.ExpertiseNote,
            CriticalNote: result.CriticalNote,
            ServiceType: order.ServiceType,
            DokterPerujukName: order.DokterPerujukName,
            LayananPerujukName: order.LayananPerujukName,
            HospitalAddress: profile?.Alamat ?? string.Empty,
            HospitalCity: profile?.Kota ?? string.Empty,
            HospitalPhone: profile?.Telepon ?? string.Empty,
            HospitalEmail: profile?.Email ?? string.Empty,
            HeaderImageUrl: headerImageUrl,
            FooterImageUrl: footerImageUrl,
            SigneeType: signeeType,
            RecordedUserId: ResolvePegName(result.RecordedUserId),
            DefaultDokterLabName: defaultDokterLabName);
    }

    private string ResolvePegName(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return string.Empty;

        var trimmed = userId.Trim();
        if (trimmed.StartsWith("lis:", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var ppa = _ppaRepo.LoadEntity(PpaType.Key(trimmed));
        return ppa.HasValue && !string.IsNullOrWhiteSpace(ppa.Value.PpaName)
            ? ppa.Value.PpaName
            : trimmed;
    }

    private string GetFirstConfigValue(string configKey)
    {
        var items = _labConfigRepo.ListByKey(configKey);
        return items
            .Select(x => x.ConfigValue?.Trim())
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))
            ?? string.Empty;
    }

    private static LabResultPdfItemView MapItem(
        LabResultItemModel item,
        string disciplineName = "",
        string testGroupName = "")
    {
        var isPending = !item.IsValueFilled;
        var display = isPending
            ? "Hasil Menyusul"
            : item.ResultType switch
            {
                LabResultTypeEnum.Numeric => item.NumericValue.ToString("G29"),
                LabResultTypeEnum.Text => item.TextValue,
                LabResultTypeEnum.Option => item.OptionValue,
                LabResultTypeEnum.Narrative => item.NarrativeValue,
                _ => ""
            };

        var flag = isPending
            ? ""
            : item.FlagStatus switch
            {
                LabResultFlagEnum.Low => item.ResultType != LabResultTypeEnum.Numeric ? "*" : "L",
                LabResultFlagEnum.High => item.ResultType != LabResultTypeEnum.Numeric ? "*" : "H",
                LabResultFlagEnum.Critical => "C",
                LabResultFlagEnum.Normal => "",
                _ => ""
            };

        return new LabResultPdfItemView(
            TestName: item.TestName,
            ComponentName: item.ComponentName,
            DisplayValue: display,
            Unit: item.Unit,
            ReferenceRangeText: item.ReferenceRangeText,
            FlagLabel: flag,
            DisciplineName: disciplineName,
            TestGroupName: testGroupName,
            ComponentCode: item.ComponentCode,
            ResultType: item.ResultType,
            NarrativeValue: item.NarrativeValue ?? string.Empty,
            OptionValue: item.OptionValue ?? string.Empty,
            TextValue: item.TextValue ?? string.Empty,
            IsPending: isPending);
    }

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
