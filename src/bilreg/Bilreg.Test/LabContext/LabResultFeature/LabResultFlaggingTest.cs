using Bilreg.Domain.LabContext.LabResultFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabResultFlaggingTest
{
    [Fact]
    public void Compute_NonNumeric_AlwaysNormal()
    {
        LabResultFlagging.Compute(LabResultTypeEnum.Text, 99m, "0-10")
            .Should().Be(LabResultFlagEnum.Normal);
    }

    [Theory]
    [InlineData(4.5, "3.5-5.5", LabResultFlagEnum.Normal)]
    [InlineData(3.0, "3.5-5.5", LabResultFlagEnum.Low)]
    [InlineData(6.0, "3.5-5.5", LabResultFlagEnum.High)]
    [InlineData(4.5, "3.5 - 5.5", LabResultFlagEnum.Normal)]
    public void Compute_Range(decimal value, string range, LabResultFlagEnum expected)
    {
        LabResultFlagging.Compute(LabResultTypeEnum.Numeric, value, range).Should().Be(expected);
    }

    [Theory]
    [InlineData(4.0, "<5", LabResultFlagEnum.Normal)]
    [InlineData(5.0, "<5", LabResultFlagEnum.High)]
    [InlineData(11.0, ">10", LabResultFlagEnum.Normal)]
    [InlineData(10.0, ">10", LabResultFlagEnum.Low)]
    public void Compute_Bounds(decimal value, string range, LabResultFlagEnum expected)
    {
        LabResultFlagging.Compute(LabResultTypeEnum.Numeric, value, range).Should().Be(expected);
    }

    [Fact]
    public void Compute_UnparseableRange_ReturnsNormal()
    {
        LabResultFlagging.Compute(LabResultTypeEnum.Numeric, 100m, "see comment")
            .Should().Be(LabResultFlagEnum.Normal);
    }

    [Theory]
    [InlineData(LabResultTypeEnum.Text, "Negatif", null, "negatif", LabResultFlagEnum.Normal)]
    [InlineData(LabResultTypeEnum.Text, "Positif", null, "Negatif", LabResultFlagEnum.High)]
    [InlineData(LabResultTypeEnum.Option, null, "non-reaktif", "Negatif / Non-Reaktif", LabResultFlagEnum.Normal)]
    [InlineData(LabResultTypeEnum.Option, null, "Reaktif", "Negatif / Non-Reaktif", LabResultFlagEnum.High)]
    [InlineData(LabResultTypeEnum.Option, null, "kuning jernih", "Kuning, Kuning Jernih", LabResultFlagEnum.Normal)]
    [InlineData(LabResultTypeEnum.Text, "Keruh", null, "Kuning, Kuning Jernih", LabResultFlagEnum.High)]
    [InlineData(LabResultTypeEnum.Text, "Positif", null, "", LabResultFlagEnum.Normal)]
    [InlineData(LabResultTypeEnum.Option, null, "", "Negatif", LabResultFlagEnum.Normal)]
    public void Compute_Qualitative_TextAndOption(
        LabResultTypeEnum resultType,
        string? textValue,
        string? optionValue,
        string referenceRangeText,
        LabResultFlagEnum expected)
    {
        LabResultFlagging.Compute(resultType, 0m, textValue, optionValue, referenceRangeText)
            .Should().Be(expected);
    }

    [Fact]
    public void Compute_Narrative_AlwaysNormal()
    {
        LabResultFlagging.Compute(LabResultTypeEnum.Narrative, 0m, "Positif", "Positif", "Negatif")
            .Should().Be(LabResultFlagEnum.Normal);
    }
}
