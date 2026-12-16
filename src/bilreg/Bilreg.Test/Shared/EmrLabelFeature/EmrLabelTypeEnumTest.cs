using Bilreg.Domain.Shared.EmrLabelFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.Shared.EmrLabelFeature;

public class EmrLabelTypeEnumTest
{
    [Theory]
    [InlineData(EmrLabelTypeEnum.Soap, "01")]
    [InlineData(EmrLabelTypeEnum.VitalSign, "02")]
    [InlineData(EmrLabelTypeEnum.Prescription, "03")]
    [InlineData(EmrLabelTypeEnum.Medication, "04")]
    [InlineData(EmrLabelTypeEnum.LabOrder, "05")]
    [InlineData(EmrLabelTypeEnum.LabResult, "06")]
    [InlineData(EmrLabelTypeEnum.RadOrder, "07")]
    [InlineData(EmrLabelTypeEnum.RadResult, "08")]
    [InlineData(EmrLabelTypeEnum.MedicalProcedure, "09")]
    [InlineData(EmrLabelTypeEnum.MedProcedurePlan, "10")]
    [InlineData(EmrLabelTypeEnum.PaResult, "11")]
    [InlineData(EmrLabelTypeEnum.AssesmentAwal, "12")]
    [InlineData(EmrLabelTypeEnum.Adime, "13")]
    [InlineData(EmrLabelTypeEnum.OtherDocuments, "14")]
    [InlineData(EmrLabelTypeEnum.NoteDrawing, "15")]
    [InlineData(EmrLabelTypeEnum.Letter, "16")]
    [InlineData(EmrLabelTypeEnum.Administrative, "17")]
    [InlineData(EmrLabelTypeEnum.ResumeMedis, "18")]
    [InlineData(EmrLabelTypeEnum.Sbar, "19")]
    [InlineData(EmrLabelTypeEnum.Mcu, "20")]
    [InlineData(EmrLabelTypeEnum.Ecg, "21")]
    [InlineData(EmrLabelTypeEnum.MicrobiologyResult, "22")]
    public void ToCode_And_FromCode_MapAll22Types(EmrLabelTypeEnum enumValue, string expectedCode)
    {
        enumValue.ToCode().Should().Be(expectedCode);
        EmrLabelTypeEnumExtensions.FromCode(expectedCode).Should().Be(enumValue);
    }

    [Fact]
    public void Enum_HasExactly22Values()
    {
        Enum.GetValues<EmrLabelTypeEnum>().Should().HaveCount(22);
    }

    [Fact]
    public void ToCode_WithInvalidEnumValue_ThrowsArgumentOutOfRangeException()
    {
        var invalid = (EmrLabelTypeEnum)999;

        var act = () => invalid.ToCode();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("00")]
    [InlineData("23")]
    [InlineData("invalid")]
    public void FromCode_WithInvalidCode_ThrowsArgumentException(string code)
    {
        var act = () => EmrLabelTypeEnumExtensions.FromCode(code);

        act.Should().Throw<ArgumentException>();
    }
}
