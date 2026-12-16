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
}
