using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Infrastructure.ApotekContext.QueueFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class PharmacyWorkstationDalTest
{
    [Fact]
    public void Repo_SaveChanges_Inserts_WhenNotExisting_And_Updates_WhenExisting()
    {
        var dal = new Mock<IPharmacyWorkstationDal>();
        var repo = new PharmacyWorkstationRepo(dal.Object);

        dal.Setup(x => x.GetData(It.IsAny<IPharmacyWorkstationKey>())).Returns((PharmacyWorkstationDto)null!);
        var created = PharmacyWorkstationModel.Create("WS-OP-01", "LYAPT", WorkstationTypeEnum.Operator, "Loket 1");

        repo.SaveChanges(created);

        dal.Verify(x => x.Insert(It.Is<PharmacyWorkstationDto>(d =>
            d.WorkstationId == "WS-OP-01" &&
            d.LayananId == "LYAPT" &&
            d.WorkstationType == (int)WorkstationTypeEnum.Operator &&
            d.DisplayName == "Loket 1" &&
            d.Active)), Times.Once);

        var existingDto = new PharmacyWorkstationDto(
            "WS-OP-01", "LYAPT", 1, "Loket 1", true,
            "SYSTEM", DateTime.Now, "SYSTEM", DateTime.Now, "", new DateTime(3000, 1, 1));
        dal.Setup(x => x.GetData(It.IsAny<IPharmacyWorkstationKey>())).Returns(existingDto);

        created.Update("LYIGD", WorkstationTypeEnum.Kiosk, "Kiosk IGD");
        created.Deactivate();
        repo.SaveChanges(created);

        dal.Verify(x => x.Update(It.Is<PharmacyWorkstationDto>(d =>
            d.WorkstationId == "WS-OP-01" &&
            d.LayananId == "LYIGD" &&
            d.WorkstationType == (int)WorkstationTypeEnum.Kiosk &&
            d.DisplayName == "Kiosk IGD" &&
            !d.Active)), Times.Once);
    }

    [Fact]
    public void Repo_ListData_And_HasActiveCall_DelegateToDal()
    {
        var dal = new Mock<IPharmacyWorkstationDal>();
        dal.Setup(x => x.ListData("LYAPT", (int)WorkstationTypeEnum.Operator, true))
            .Returns([
                new PharmacyWorkstationDto(
                    "WS-OP-01", "LYAPT", 1, "Loket 1", true,
                    "SYSTEM", DateTime.Now, "SYSTEM", DateTime.Now, "", new DateTime(3000, 1, 1))
            ]);
        dal.Setup(x => x.HasActiveCall("WS-OP-01")).Returns(true);

        var repo = new PharmacyWorkstationRepo(dal.Object);
        var list = repo.ListData("LYAPT", WorkstationTypeEnum.Operator, activeOnly: true);

        list.Should().ContainSingle();
        list[0].WorkstationType.Should().Be(WorkstationTypeEnum.Operator);
        repo.HasActiveCall("WS-OP-01").Should().BeTrue();
    }
}
