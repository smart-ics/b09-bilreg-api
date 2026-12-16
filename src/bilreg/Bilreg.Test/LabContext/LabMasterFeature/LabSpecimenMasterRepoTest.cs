using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Infrastructure.LabContext.LabMasterFeature;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.LabContext.LabMasterFeature;

public class LabSpecimenMasterRepoTest
{
    private readonly Mock<ILabSpecimenMasterDal> _dalMock = new();
    private readonly LabSpecimenMasterRepo _sut;

    public LabSpecimenMasterRepoTest()
    {
        _sut = new LabSpecimenMasterRepo(_dalMock.Object);
    }

    [Fact]
    public void SaveChanges_WhenNotExists_CallsInsert()
    {
        var model = LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1");
        _dalMock.Setup(d => d.GetData(It.IsAny<ILabSpecimenKey>())).Returns((LabSpecimenMasterDto?)null);

        _sut.SaveChanges(model);

        _dalMock.Verify(d => d.Insert(It.Is<LabSpecimenMasterDto>(dto => dto.SpecimenId == "SPM-SERUM")), Times.Once);
        _dalMock.Verify(d => d.Update(It.IsAny<LabSpecimenMasterDto>()), Times.Never);
    }

    [Fact]
    public void SaveChanges_WhenExists_CallsUpdate()
    {
        var model = LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1");
        var existingDto = LabSpecimenMasterDto.FromModel(model);
        _dalMock.Setup(d => d.GetData(It.IsAny<ILabSpecimenKey>())).Returns(existingDto);

        _sut.SaveChanges(model);

        _dalMock.Verify(d => d.Update(It.Is<LabSpecimenMasterDto>(dto => dto.SpecimenId == "SPM-SERUM")), Times.Once);
        _dalMock.Verify(d => d.Insert(It.IsAny<LabSpecimenMasterDto>()), Times.Never);
    }

    [Fact]
    public void LoadEntity_WhenFound_ReturnsSome()
    {
        var model = LabSpecimenMasterModel.Create("SPM-URINE", "URINE", "Urine", "122575003", true, "admin1");
        _dalMock.Setup(d => d.GetData(It.IsAny<ILabSpecimenKey>())).Returns(LabSpecimenMasterDto.FromModel(model));

        var result = _sut.LoadEntity(LabSpecimenMasterModel.Key("SPM-URINE"));

        result.HasValue.Should().BeTrue();
        result.Match(onSome: m => m.SnomedCode.Should().Be("122575003"), onNone: () => Assert.Fail("Expected value"));
    }

    [Fact]
    public void ListData_WithSearchAndActive_DelegatesToDal()
    {
        var dto = LabSpecimenMasterDto.FromModel(
            LabSpecimenMasterModel.Create("SPM-URINE", "URINE", "Urine", "122575003", true, "admin1"));
        _dalMock.Setup(d => d.ListData("Urine", true)).Returns(new[] { dto });

        var result = _sut.ListData("Urine", true).ToList();

        result.Should().HaveCount(1);
        result[0].SpecimenId.Should().Be("SPM-URINE");
    }
}
