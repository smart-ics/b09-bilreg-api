using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabComponentMasterFeature;

public class LabComponentMasterModelTest
{
    [Fact]
    public void Create_WithLoincScaleAndOptions_SetsProperties()
    {
        var options = new[]
        {
            new LabComponentOptionModel(1, "A", "Golongan Darah A", "LA19710-5", "http://loinc.org"),
            new LabComponentOptionModel(2, "B", "Golongan Darah B", "LA19709-7", "http://loinc.org")
        };

        var model = LabComponentMasterModel.Create(
            "MLC0022",
            "882-1",
            "ABO",
            "ABO Blood Group",
            LabResultTypeEnum.Option,
            string.Empty,
            true,
            true,
            "Golongan Darah ABO",
            LoincScaleEnum.Nominal,
            options);

        model.LoincCode.Should().Be("882-1");
        model.LoincScale.Should().Be(LoincScaleEnum.Nominal);
        model.Options.Should().HaveCount(2);
        model.Options[0].TerminologyCode.Should().Be("LA19710-5");
    }

    [Fact]
    public void Create_WithDuplicateOptionSequence_ThrowsInvalidOperationException()
    {
        var options = new[]
        {
            new LabComponentOptionModel(1, "A", "A", "LA19710-5", "http://loinc.org"),
            new LabComponentOptionModel(1, "B", "B", "LA19709-7", "http://loinc.org")
        };

        var act = () => LabComponentMasterModel.Create(
            "MLC0022",
            "882-1",
            "ABO",
            "ABO Blood Group",
            LabResultTypeEnum.Option,
            string.Empty,
            true,
            true,
            "Golongan Darah ABO",
            LoincScaleEnum.Nominal,
            options);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*LAB_DUPLICATE_OPTION_SEQUENCE*");
    }

    [Fact]
    public void ApplyUpdate_UpdatesLoincScaleAndOptions()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0069",
            "5196-1",
            "HBSAG",
            "HBsAg",
            LabResultTypeEnum.Option,
            string.Empty,
            true,
            true,
            "HBsAg",
            LoincScaleEnum.Ordinal,
            [new LabComponentOptionModel(1, "Negative", "Negatif", "260385009", "http://snomed.info/sct")]);

        var updated = model.ApplyUpdate(
            "5196-1",
            "HBSAG",
            "HBsAg",
            LabResultTypeEnum.Option,
            string.Empty,
            true,
            true,
            "HBsAg",
            LoincScaleEnum.Ordinal,
            [
                new LabComponentOptionModel(1, "Negative", "Negatif", "260385009", "http://snomed.info/sct"),
                new LabComponentOptionModel(2, "Positive", "Positif", "10828004", "http://snomed.info/sct")
            ]);

        updated.Options.Should().HaveCount(2);
        updated.Options[1].TerminologyCode.Should().Be("10828004");
    }
}
