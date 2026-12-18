using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabComponentMasterFeature;

public class LabReferenceRangeRuleModelTest
{
    [Fact]
    public void Constructor_AutoFormatsNumericReferenceRangeText_WhenEmpty()
    {
        var both = new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 18m, null, 13.0m, 17.0m);
        var upperOnly = new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, null, 140m);
        var lowerOnly = new LabReferenceRangeRuleModel(3, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 10m, null);
        var explicitText = new LabReferenceRangeRuleModel(4, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 10m, 20m, referenceRangeText: "Custom Text");

        both.ReferenceRangeText.Should().Be("13.0 - 17.0");
        upperOnly.ReferenceRangeText.Should().Be("< 140");
        lowerOnly.ReferenceRangeText.Should().Be("> 10");
        explicitText.ReferenceRangeText.Should().Be("Custom Text");
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(10, 10)]
    [InlineData(15, 10)]
    public void Constructor_InvalidAgeRange_Throws(decimal minAge, decimal maxAge)
    {
        var act = () => new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, minAge, maxAge, 1m, 5m);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_NormalLowGreaterThanNormalHigh_Throws()
    {
        var act = () => new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 10m, 5m);
        act.Should().Throw<ArgumentException>().WithMessage("*LAB_INVALID_NORMAL_RANGE*");
    }

    [Theory]
    [InlineData(10, 20, 10, 25)]
    [InlineData(10, 20, 11, 25)]
    [InlineData(10, 20, 5, 20)]
    [InlineData(10, 20, 5, 19)]
    public void Constructor_InvalidCriticalBounds_Throws(decimal normLow, decimal normHigh, decimal critLow, decimal critHigh)
    {
        var act = () => new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, normLow, normHigh, critLow, critHigh);
        act.Should().Throw<ArgumentException>().WithMessage("*LAB_INVALID_CRIT_RANGE*");
    }

    [Fact]
    public void ValidateRules_AllowsHalfOpenAdjacentAndCrossGenderIntervals()
    {
        var rules = new[]
        {
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Day, 0m, 30m, 14m, 20m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Month, 1m, 12m, 11m, 14m),
            new LabReferenceRangeRuleModel(3, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 1m, 18m, 12m, 16m),
            new LabReferenceRangeRuleModel(4, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 18m, null, 13m, 17m),
            new LabReferenceRangeRuleModel(5, LabReferenceGenderEnum.Female, LabAgeUnitEnum.Year, 18m, null, 12m, 15m),
            new LabReferenceRangeRuleModel(6, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 12m, 16m)
        };

        var act = () => LabReferenceRangeRuleModel.ValidateRules(rules);
        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateRules_OverlappingSameGender_ThrowsInvalidOperationException()
    {
        var rules = new[]
        {
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 0m, 18m, 12m, 16m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 15m, null, 13m, 17m)
        };

        var act = () => LabReferenceRangeRuleModel.ValidateRules(rules);
        act.Should().Throw<InvalidOperationException>().WithMessage("*LAB_OVERLAPPING_REFERENCE_RANGE*");
    }

    [Fact]
    public void MasterAndTestComponent_RejectOverlappingRules()
    {
        var overlapping = new[]
        {
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Day, 0m, 10m, 1m, 2m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Day, 5m, 20m, 1m, 2m)
        };

        var actMaster = () => LabComponentMasterModel.Create(
            "MLC0001", null, "HB", "Hemoglobin", LabResultTypeEnum.Numeric, "g/dL", true, true,
            referenceRanges: overlapping);

        var actComp = () => new LabTestComponentModel(1, "MLC0001", "", false, true, overlapping);

        actMaster.Should().Throw<InvalidOperationException>().WithMessage("*LAB_OVERLAPPING_REFERENCE_RANGE*");
        actComp.Should().Throw<InvalidOperationException>().WithMessage("*LAB_OVERLAPPING_REFERENCE_RANGE*");
    }
}
