using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Infrastructure.ApotekContext.QueueFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class ServicePointWorkstationDalTest
{
    [Fact]
    public void Repo_ListByWorkstation_And_ReplaceByWorkstation_MapModelsCorrectly()
    {
        var dal = new Mock<IServicePointWorkstationDal>();
        var now = new DateTime(2026, 12, 18, 9, 0, 0);
        dal.Setup(x => x.ListByWorkstation("WS-OP-01"))
            .Returns([
                new ServicePointWorkstationDto("SP-FAR-BPJS", "WS-OP-01", 1, "admin", now),
                new ServicePointWorkstationDto("SP-FAR-UMUM", "WS-OP-01", 2, "admin", now)
            ]);

        var repo = new ServicePointWorkstationRepo(dal.Object);
        var items = repo.ListByWorkstation("WS-OP-01");

        items.Should().HaveCount(2);
        items[0].ServicePointId.Should().Be("SP-FAR-BPJS");
        items[0].SortOrder.Should().Be(1);
        items[1].ServicePointId.Should().Be("SP-FAR-UMUM");

        repo.ReplaceByWorkstation("WS-OP-01", items);

        dal.Verify(x => x.ReplaceByWorkstation(
            "WS-OP-01",
            It.Is<IEnumerable<ServicePointWorkstationDto>>(d => d.Count() == 2)), Times.Once);
    }
}
