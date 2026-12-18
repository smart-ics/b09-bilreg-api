using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.LabContext.LabComponentMasterFeature;

public class LabComponentMasterRepoTest
{
    private readonly Mock<ILabComponentMasterDal> _dalMock = new();
    private readonly Mock<ILabComponentOptionDal> _optionDalMock = new();
    private readonly Mock<ILabComponentRefRangeDal> _refRangeDalMock = new();

    [Fact]
    public void LoadEntity_LoadsOptionsAndMapsLoincScale()
    {
        var dto = new LabComponentMasterDto(
            "MLC0022", "882-1", "ABO", "ABO Blood Group", "Golongan Darah ABO",
            (int)LabResultTypeEnum.Option, "", true, true,
            "SEED", new DateTime(3000, 1, 1), "SEED", new DateTime(3000, 1, 1), "", new DateTime(3000, 1, 1),
            "Nominal");

        _dalMock.Setup(d => d.GetData(It.IsAny<ILabComponentMasterKey>())).Returns(dto);
        _optionDalMock.Setup(d => d.ListData(It.IsAny<ILabComponentMasterKey>())).Returns([
            new LabComponentOptionDto("MLC0022", 1, "A", "Golongan Darah A", "LA19710-5", "http://loinc.org", true)
        ]);

        var repo = new LabComponentMasterRepo(_dalMock.Object, _optionDalMock.Object);
        var loaded = repo.LoadEntity(LabComponentMasterModel.Key("MLC0022"));

        loaded.HasValue.Should().BeTrue();
        loaded.Value.LoincScale.Should().Be(LoincScaleEnum.Nominal);
        loaded.Value.Options.Should().HaveCount(1);
        loaded.Value.Options[0].TerminologyCode.Should().Be("LA19710-5");
    }

    [Fact]
    public void SaveChanges_WhenNew_InsertsMasterAndReplacesOptions()
    {
        _dalMock.Setup(d => d.GetData(It.IsAny<ILabComponentMasterKey>())).Returns((LabComponentMasterDto)null!);

        var model = LabComponentMasterModel.Create(
            "MLC00AA",
            "1234-5",
            "TEST_OPT",
            "Test Option",
            LabResultTypeEnum.Option,
            string.Empty,
            false,
            true,
            "Tes Opsi",
            LoincScaleEnum.Ordinal,
            [new LabComponentOptionModel(1, "Positive", "Positif", "10828004", "http://snomed.info/sct")]);

        var repo = new LabComponentMasterRepo(_dalMock.Object, _optionDalMock.Object);
        repo.SaveChanges(model);

        _dalMock.Verify(d => d.Insert(It.Is<LabComponentMasterDto>(x => x.ComponentId == "MLC00AA" && x.LoincScale == "Ordinal")), Times.Once);
        _optionDalMock.Verify(d => d.Delete(It.Is<ILabComponentMasterKey>(k => k.ComponentId == "MLC00AA")), Times.Once);
        _optionDalMock.Verify(d => d.Insert(It.Is<IEnumerable<LabComponentOptionDto>>(x => x.Count() == 1)), Times.Once);
    }

    [Fact]
    public void AllocateNextComponentId_IncrementsHexSequence()
    {
        _dalMock.Setup(d => d.GetMaxComponentId()).Returns("MLC00A9");

        var repo = new LabComponentMasterRepo(_dalMock.Object, _optionDalMock.Object);
        var next = repo.AllocateNextComponentId();

        next.Should().Be("MLC00AA");
    }

    [Fact]
    public void LoadEntity_LoadsReferenceRanges()
    {
        var dto = new LabComponentMasterDto(
            "MLC0001", "718-7", "HB", "Hemoglobin", "Hemoglobin",
            (int)LabResultTypeEnum.Numeric, "g/dL", true, true,
            "SEED", new DateTime(3000, 1, 1), "SEED", new DateTime(3000, 1, 1), "", new DateTime(3000, 1, 1),
            "Quantitative");

        _dalMock.Setup(d => d.GetData(It.IsAny<ILabComponentMasterKey>())).Returns(dto);
        _optionDalMock.Setup(d => d.ListData(It.IsAny<ILabComponentMasterKey>())).Returns([]);
        _refRangeDalMock.Setup(d => d.ListData(It.IsAny<ILabComponentMasterKey>())).Returns([
            new LabComponentRefRangeDto("MLC0001", 1, "Male", (int)LabAgeUnitEnum.Year, 15m, null, 13.0m, 17.0m, 7.0m, 20.0m, "13.0 - 17.0"),
            new LabComponentRefRangeDto("MLC0001", 2, "P", (int)LabAgeUnitEnum.Year, 15m, null, 12.0m, 15.0m, 7.0m, 20.0m, "12.0 - 15.0")
        ]);

        var repo = new LabComponentMasterRepo(_dalMock.Object, _optionDalMock.Object, _refRangeDalMock.Object);
        var loaded = repo.LoadEntity(LabComponentMasterModel.Key("MLC0001"));

        loaded.HasValue.Should().BeTrue();
        loaded.Value.ReferenceRanges.Should().HaveCount(2);
        loaded.Value.ReferenceRanges[0].Gender.Should().Be(LabReferenceGenderEnum.Male);
        loaded.Value.ReferenceRanges[0].CritLow.Should().Be(7.0m);
        loaded.Value.ReferenceRanges[1].Gender.Should().Be(LabReferenceGenderEnum.Female);
    }

    [Fact]
    public void SaveChanges_WhenNew_ReplacesReferenceRanges()
    {
        _dalMock.Setup(d => d.GetData(It.IsAny<ILabComponentMasterKey>())).Returns((LabComponentMasterDto)null!);

        var model = LabComponentMasterModel.Create(
            "MLC00AB",
            "718-7",
            "HB_TEST",
            "Hemoglobin Test",
            LabResultTypeEnum.Numeric,
            "g/dL",
            false,
            true,
            "Hemoglobin Tes",
            LoincScaleEnum.Quantitative,
            [],
            [
                new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 15m, null, 13.0m, 17.0m, 7.0m, 20.0m)
            ]);

        var repo = new LabComponentMasterRepo(_dalMock.Object, _optionDalMock.Object, _refRangeDalMock.Object);
        repo.SaveChanges(model);

        _refRangeDalMock.Verify(d => d.Delete(It.Is<ILabComponentMasterKey>(k => k.ComponentId == "MLC00AB")), Times.Once);
        _refRangeDalMock.Verify(d => d.Insert(It.Is<IEnumerable<LabComponentRefRangeDto>>(list =>
            list.Count() == 1
            && list.First().Gender == "Male"
            && list.First().AgeUnit == (int)LabAgeUnitEnum.Year
            && list.First().NormalLow == 13.0m
            && list.First().CritHigh == 20.0m)), Times.Once);
    }
}
