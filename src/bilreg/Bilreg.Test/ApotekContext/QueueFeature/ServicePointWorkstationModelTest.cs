using Bilreg.Domain.ApotekContext.QueueFeature;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.QueueFeature;

public class ServicePointWorkstationModelTest
{
    [Fact]
    public void Create_and_Rehydrate_initialize_assignment()
    {
        var now = new DateTime(2026, 12, 18, 10, 0, 0);
        var model = ServicePointWorkstationModel.Create(" SP-FAR-BPJS ", " APT-RCV-01 ", 1, " admin ", now);

        model.ServicePointId.Should().Be("SP-FAR-BPJS");
        model.WorkstationId.Should().Be("APT-RCV-01");
        model.SortOrder.Should().Be(1);
        model.CrtUser.Should().Be("admin");
        model.CrtDate.Should().Be(now);

        var rehydrated = ServicePointWorkstationModel.Rehydrate("SP-FAR-BPJS", "APT-RCV-01", 2, "", now);
        rehydrated.SortOrder.Should().Be(2);
    }

    [Fact]
    public void Create_throws_on_missing_keys_or_negative_sort_order()
    {
        var now = DateTime.UtcNow;

        Action blankSp = () => ServicePointWorkstationModel.Create("", "WS01", 0, "u", now);
        blankSp.Should().Throw<ArgumentException>().WithParameterName("servicePointId");

        Action blankWs = () => ServicePointWorkstationModel.Create("SP01", "", 0, "u", now);
        blankWs.Should().Throw<ArgumentException>().WithParameterName("workstationId");

        Action negSort = () => ServicePointWorkstationModel.Create("SP01", "WS01", -1, "u", now);
        negSort.Should().Throw<ArgumentException>().WithParameterName("sortOrder");
    }
}
