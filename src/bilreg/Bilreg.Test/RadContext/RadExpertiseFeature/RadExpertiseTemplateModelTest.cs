using Bilreg.Domain.RadContext.RadExpertiseFeature;
using Bilreg.Domain.RadContext.RadOrderFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.RadContext.RadExpertiseFeature;

public class RadExpertiseTemplateModelTest
{
    private static readonly AuditInfoType CreatedAudit = new("RAD01", new DateTime(2026, 12, 18, 9, 0, 0));
    private static readonly AuditInfoType UpdatedAudit = new("RAD02", new DateTime(2026, 12, 18, 10, 0, 0));

    [Fact]
    public void Create_WithValidGlobalTemplate_SetsPropertiesAndActive()
    {
        var model = RadExpertiseTemplateModel.Create(
            templateId: "RET0000001",
            templateName: "  CT Kepala Normal  ",
            modality: "CT",
            tarifId: null,
            tarifName: null,
            findingsTemplate: "Tidak tampak lesi hipodens/hiperdens.",
            impressionTemplate: "CT Scan Kepala dalam batas normal.",
            recommendationTemplate: "Korelasi klinis.",
            created: CreatedAudit);

        model.TemplateId.Should().Be("RET0000001");
        model.TemplateName.Should().Be("CT Kepala Normal");
        model.Modality.Should().Be(RadModalityEnum.CT);
        model.TarifId.Should().BeEmpty();
        model.TarifName.Should().BeEmpty();
        model.FindingsTemplate.Should().Be("Tidak tampak lesi hipodens/hiperdens.");
        model.ImpressionTemplate.Should().Be("CT Scan Kepala dalam batas normal.");
        model.RecommendationTemplate.Should().Be("Korelasi klinis.");
        model.IsActive.Should().BeTrue();
        model.AuditTrail.Created.Should().Be(CreatedAudit);
        model.AuditTrail.Modified.Should().Be(CreatedAudit);
    }

    [Theory]
    [InlineData("MRI", RadModalityEnum.MR)]
    [InlineData("mr", RadModalityEnum.MR)]
    [InlineData("USG", RadModalityEnum.US)]
    [InlineData("us", RadModalityEnum.US)]
    [InlineData("CR", RadModalityEnum.CR)]
    [InlineData("DX", RadModalityEnum.DX)]
    public void Create_NormalizesModalityAliases(string rawModality, RadModalityEnum expected)
    {
        var model = RadExpertiseTemplateModel.Create(
            templateId: "RET0000002",
            templateName: "Template Uji",
            modality: rawModality,
            tarifId: "TRF001",
            tarifName: "Tarif Uji",
            findingsTemplate: "",
            impressionTemplate: "",
            recommendationTemplate: "",
            created: CreatedAudit);

        model.Modality.Should().Be(expected);
        model.TarifId.Should().Be("TRF001");
        model.TarifName.Should().Be("Tarif Uji");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyTemplateName_ThrowsArgumentException(string invalidName)
    {
        var act = () => RadExpertiseTemplateModel.Create(
            templateId: "RET0000003",
            templateName: invalidName,
            modality: "CT",
            tarifId: null,
            tarifName: null,
            findingsTemplate: "",
            impressionTemplate: "",
            recommendationTemplate: "",
            created: CreatedAudit);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("templateName");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("UNKNOWN")]
    public void Create_WithInvalidModality_ThrowsArgumentException(string invalidModality)
    {
        var act = () => RadExpertiseTemplateModel.Create(
            templateId: "RET0000004",
            templateName: "Template Valid",
            modality: invalidModality,
            tarifId: null,
            tarifName: null,
            findingsTemplate: "",
            impressionTemplate: "",
            recommendationTemplate: "",
            created: CreatedAudit);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("modality");
    }

    [Fact]
    public void Update_WithValidInput_UpdatesFieldsAndPreservesCreatedAudit()
    {
        var model = RadExpertiseTemplateModel.Create(
            templateId: "RET0000005",
            templateName: "Thorax PA Normal",
            modality: "CR",
            tarifId: null,
            tarifName: null,
            findingsTemplate: "Cor dan pulmo normal.",
            impressionTemplate: "Normal thorax.",
            recommendationTemplate: "",
            created: CreatedAudit);

        model.Update(
            templateName: "Thorax PA Revisi",
            modality: "DX",
            tarifId: "TRF010",
            tarifName: "Foto Thorax",
            findingsTemplate: "Cor membesar ringan.",
            impressionTemplate: "Kardiomegali ringan.",
            recommendationTemplate: "Echocardiography.",
            isActive: false,
            updated: UpdatedAudit);

        model.TemplateName.Should().Be("Thorax PA Revisi");
        model.Modality.Should().Be(RadModalityEnum.DX);
        model.TarifId.Should().Be("TRF010");
        model.TarifName.Should().Be("Foto Thorax");
        model.FindingsTemplate.Should().Be("Cor membesar ringan.");
        model.ImpressionTemplate.Should().Be("Kardiomegali ringan.");
        model.RecommendationTemplate.Should().Be("Echocardiography.");
        model.IsActive.Should().BeFalse();
        model.AuditTrail.Created.Should().Be(CreatedAudit);
        model.AuditTrail.Modified.Should().Be(UpdatedAudit);
    }

    [Fact]
    public void SetActive_UpdatesStatusAndAudit()
    {
        var model = RadExpertiseTemplateModel.Create(
            templateId: "RET0000006",
            templateName: "USG Abdomen Normal",
            modality: "US",
            tarifId: null,
            tarifName: null,
            findingsTemplate: "Hepar normal.",
            impressionTemplate: "USG Abdomen normal.",
            recommendationTemplate: "",
            created: CreatedAudit);

        model.SetActive(false, UpdatedAudit);

        model.IsActive.Should().BeFalse();
        model.AuditTrail.Modified.Should().Be(UpdatedAudit);
    }
}
