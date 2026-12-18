using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabOrderFeature;

public class LabReferenceRangeResolverTest
{
    private static LabComponentMasterModel CreateMaster(params LabReferenceRangeRuleModel[] rules) =>
        LabComponentMasterModel.Create(
            "MLC0001", "718-7", "HB", "Hemoglobin", LabResultTypeEnum.Numeric, "g/dL", true, true,
            referenceRanges: rules);

    [Fact]
    public void Resolve_NewbornZeroDays_MatchesZeroToSevenDayRule()
    {
        var master = CreateMaster(
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Day, 0m, 7m, 14.5m, 22.5m, 10m, 25m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Day, 7m, 30m, 13.5m, 20.0m),
            new LabReferenceRangeRuleModel(3, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 12.0m, 16.0m));

        var birth = new DateTime(2026, 5, 1, 8, 0, 0);
        var order = new DateTime(2026, 5, 1, 14, 30, 0);

        var resolved = LabReferenceRangeResolver.Resolve(master, null, "L", birth, order);

        resolved.ReferenceRangeText.Should().Be("14.5 - 22.5");
        resolved.RefRangeLow.Should().Be(14.5m);
        resolved.RefRangeHigh.Should().Be(22.5m);
        resolved.CritLow.Should().Be(10m);
        resolved.CritHigh.Should().Be(25m);
    }

    [Fact]
    public void Resolve_HalfOpenBoundaries_RespectMonthAndYearExactCalendarAge()
    {
        var master = CreateMaster(
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Day, 0m, 7m, 14.5m, 22.5m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Month, 1m, 12m, 10.5m, 13.5m),
            new LabReferenceRangeRuleModel(3, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 18m, null, 13.0m, 17.0m),
            new LabReferenceRangeRuleModel(4, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 11.5m, 15.5m));

        // Exactly 7 days -> leaves [0, 7) Day, not yet 1 month -> falls to general Any
        var sevenDays = LabReferenceRangeResolver.Resolve(master, null, "L", new DateTime(2026, 1, 1), new DateTime(2026, 1, 8));
        sevenDays.ReferenceRangeText.Should().Be("11.5 - 15.5");

        // Exactly 1 calendar month (Jan 15 -> Feb 15) -> matches [1, 12) Month
        var oneMonth = LabReferenceRangeResolver.Resolve(master, null, "L", new DateTime(2026, 1, 15), new DateTime(2026, 2, 15));
        oneMonth.ReferenceRangeText.Should().Be("10.5 - 13.5");

        // Day before 18th birthday -> 17 years -> does not match Male [18, null), falls to general Any
        var almostAdult = LabReferenceRangeResolver.Resolve(master, null, "L", new DateTime(2008, 5, 10), new DateTime(2026, 5, 9));
        almostAdult.ReferenceRangeText.Should().Be("11.5 - 15.5");

        // On 18th birthday -> 18 years -> matches Male [18, null)
        var adult = LabReferenceRangeResolver.Resolve(master, null, "L", new DateTime(2008, 5, 10), new DateTime(2026, 5, 10));
        adult.ReferenceRangeText.Should().Be("13.0 - 17.0");
    }

    [Fact]
    public void Resolve_RespectsPriorityHierarchy_TestStructured_ThenTestText_ThenMaster()
    {
        var master = CreateMaster(
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 18m, null, 13.0m, 17.0m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 12.0m, 16.0m));

        var compWithStructured = new LabTestComponentModel(
            1, "MLC0001", "Legacy Override", false, true,
            [new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 18m, null, 14.0m, 18.0m, 8.0m, 21.0m)]);

        var compWithTextOnly = new LabTestComponentModel(1, "MLC0001", "13.5 - 17.5", false, true);

        var birth = new DateTime(1995, 1, 1);
        var order = new DateTime(2026, 1, 1);

        var fromStructured = LabReferenceRangeResolver.Resolve(master, compWithStructured, "L", birth, order);
        fromStructured.ReferenceRangeText.Should().Be("14.0 - 18.0");
        fromStructured.RefRangeLow.Should().Be(14.0m);
        fromStructured.CritHigh.Should().Be(21.0m);

        var fromTextOverride = LabReferenceRangeResolver.Resolve(master, compWithTextOnly, "L", birth, order);
        fromTextOverride.ReferenceRangeText.Should().Be("13.5 - 17.5");
        fromTextOverride.RefRangeLow.Should().BeNull();

        var fromMaster = LabReferenceRangeResolver.Resolve(master, null, "L", birth, order);
        fromMaster.ReferenceRangeText.Should().Be("13.0 - 17.0");
        fromMaster.RefRangeLow.Should().Be(13.0m);
    }

    [Fact]
    public void Resolve_MissingDemographics_FallsBackSafelyToGeneralAny()
    {
        var master = CreateMaster(
            new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 18m, null, 13.0m, 17.0m),
            new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, 18m, 11.0m, 15.0m),
            new LabReferenceRangeRuleModel(3, LabReferenceGenderEnum.Any, LabAgeUnitEnum.Year, 0m, null, 12.0m, 16.0m));

        var missingBirth = LabReferenceRangeResolver.Resolve(master, null, "L", new DateTime(3000, 1, 1), new DateTime(2026, 1, 1));
        missingBirth.ReferenceRangeText.Should().Be("12.0 - 16.0");

        var missingGender = LabReferenceRangeResolver.Resolve(master, null, "-", new DateTime(1995, 1, 1), new DateTime(2026, 1, 1));
        missingGender.ReferenceRangeText.Should().Be("12.0 - 16.0");
    }
}
