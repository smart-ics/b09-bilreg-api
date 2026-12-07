using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext.RequestStokFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.InventoryContext.RequestStokFeature;

public class RequestStokModelTest
{
    private static readonly BrgReff SampleBrg = new("BRG001", "Paracetamol 500mg");
    private static readonly LayananReff SampleLayanan = new("LYN001", "Poli Umum");
    private static readonly SatuanReff SampleSatuan = new("TAB", "Tablet");
    private static readonly GroupRekDkType SampleGroup = GroupRekDkType.Obat;

    [Fact]
    public void Create_WithValidInput_ShouldInitializeOpenRequest()
    {
        var timestamp = new DateTime(2026, 12, 3, 10, 0, 0);

        var model = RequestStokModel.Create(
            SampleBrg,
            SampleLayanan,
            10m,
            SampleSatuan,
            SampleGroup,
            "USR01",
            timestamp);

        model.RequestStokId.Should().NotBeNullOrWhiteSpace();
        model.Brg.Should().Be(SampleBrg);
        model.Layanan.Should().Be(SampleLayanan);
        model.RequestQty.Should().Be(10m);
        model.ReceivedQty.Should().Be(0m);
        model.OutstandingQty.Should().Be(10m);
        model.IsClosed.Should().BeFalse();
        model.Satuan.Should().Be(SampleSatuan);
        model.GroupRekDk.Should().Be(SampleGroup);
        model.LastRequestDate.Should().Be(timestamp);
        model.Priority.Should().Be(RequestStokPriorityEnum.Cito);
        model.AuditTrail.Created.UserId.Should().Be("USR01");
        model.AuditTrail.Created.Timestamp.Should().Be(timestamp);
    }

    [Fact]
    public void Create_WithRutinPriority_ShouldSetRutin()
    {
        var timestamp = new DateTime(2026, 12, 3, 10, 0, 0);

        var model = RequestStokModel.Create(
            SampleBrg,
            SampleLayanan,
            10m,
            SampleSatuan,
            SampleGroup,
            "USR01",
            timestamp,
            RequestStokPriorityEnum.Rutin);

        model.Priority.Should().Be(RequestStokPriorityEnum.Rutin);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_WhenQtyLessThanOrEqualToZero_ShouldThrowArgumentException(decimal invalidQty)
    {
        var act = () => RequestStokModel.Create(
            SampleBrg,
            SampleLayanan,
            invalidQty,
            SampleSatuan,
            SampleGroup,
            "USR01",
            new DateTime(2026, 12, 3, 10, 0, 0));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AddRequest_WhenOpen_ShouldAccumulateRequestQtyAndUpdateLastRequestDate()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1);

        model.AddRequest(5m, "USR02", t2);

        model.RequestQty.Should().Be(15m);
        model.ReceivedQty.Should().Be(0m);
        model.OutstandingQty.Should().Be(15m);
        model.IsClosed.Should().BeFalse();
        model.LastRequestDate.Should().Be(t2);
        model.AuditTrail.Modified.UserId.Should().Be("USR02");
        model.AuditTrail.Modified.Timestamp.Should().Be(t2);
    }

    [Fact]
    public void AddRequest_WhenClosed_ShouldReopenAndResetCycle()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var t3 = new DateTime(2026, 12, 3, 12, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1);
        model.Receive(10m, "GUDANG1", t2);
        model.IsClosed.Should().BeTrue();

        model.AddRequest(7m, "USR01", t3);

        model.IsClosed.Should().BeFalse();
        model.RequestQty.Should().Be(7m);
        model.ReceivedQty.Should().Be(0m);
        model.OutstandingQty.Should().Be(7m);
        model.LastRequestDate.Should().Be(t3);
    }

    [Fact]
    public void AddRequest_WhenOpenRutinAndNewCito_ShouldEscalateToCito()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1, RequestStokPriorityEnum.Rutin);

        model.AddRequest(5m, RequestStokPriorityEnum.Cito, "USR02", t2);

        model.Priority.Should().Be(RequestStokPriorityEnum.Cito);
        model.RequestQty.Should().Be(15m);
    }

    [Fact]
    public void AddRequest_WhenOpenCitoAndNewRutin_ShouldKeepStickyCito()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1, RequestStokPriorityEnum.Cito);

        model.AddRequest(5m, RequestStokPriorityEnum.Rutin, "USR02", t2);

        model.Priority.Should().Be(RequestStokPriorityEnum.Cito);
        model.RequestQty.Should().Be(15m);
    }

    [Fact]
    public void AddRequest_WhenOpenRutinAndNewRutin_ShouldRemainRutin()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1, RequestStokPriorityEnum.Rutin);

        model.AddRequest(5m, RequestStokPriorityEnum.Rutin, "USR02", t2);

        model.Priority.Should().Be(RequestStokPriorityEnum.Rutin);
    }

    [Theory]
    [InlineData(RequestStokPriorityEnum.Cito, RequestStokPriorityEnum.Rutin)]
    [InlineData(RequestStokPriorityEnum.Rutin, RequestStokPriorityEnum.Cito)]
    public void AddRequest_WhenClosed_ShouldResetPriorityToNewRequestPriority(
        RequestStokPriorityEnum initialPriority,
        RequestStokPriorityEnum newPriority)
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var t3 = new DateTime(2026, 12, 3, 12, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1, initialPriority);
        model.Receive(10m, "GUDANG1", t2);
        model.IsClosed.Should().BeTrue();

        model.AddRequest(4m, newPriority, "USR02", t3);

        model.IsClosed.Should().BeFalse();
        model.Priority.Should().Be(newPriority);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddRequest_WhenQtyLessThanOrEqualToZero_ShouldThrowArgumentException(decimal invalidQty)
    {
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", DateTime.Now);

        var act = () => model.AddRequest(invalidQty);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Receive_Partial_ShouldIncreaseReceivedQtyAndRemainOpen()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1);

        model.Receive(4m, "GUDANG1", t2);

        model.ReceivedQty.Should().Be(4m);
        model.OutstandingQty.Should().Be(6m);
        model.IsClosed.Should().BeFalse();
        model.AuditTrail.Modified.UserId.Should().Be("GUDANG1");
        model.AuditTrail.Modified.Timestamp.Should().Be(t2);
    }

    [Fact]
    public void Receive_Full_ShouldAutoClose()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1);

        model.Receive(10m, "GUDANG1", t2);

        model.ReceivedQty.Should().Be(10m);
        model.OutstandingQty.Should().Be(0m);
        model.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void Receive_ExceedingRequestQty_ShouldAutoCloseWithZeroOutstanding()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1);

        model.Receive(12m, "GUDANG1", t2);

        model.ReceivedQty.Should().Be(12m);
        model.OutstandingQty.Should().Be(0m);
        model.IsClosed.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Receive_WhenQtyLessThanOrEqualToZero_ShouldThrowArgumentException(decimal invalidQty)
    {
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", DateTime.Now);

        var act = () => model.Receive(invalidQty, "GUDANG1");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Close_ShouldMarkAsClosedAndPreserveQuantities()
    {
        var t1 = new DateTime(2026, 12, 3, 10, 0, 0);
        var t2 = new DateTime(2026, 12, 3, 11, 0, 0);
        var model = RequestStokModel.Create(
            SampleBrg, SampleLayanan, 10m, SampleSatuan, SampleGroup, "USR01", t1);
        model.Receive(3m, "GUDANG1", t1);

        model.Close("GUDANG2", t2);

        model.IsClosed.Should().BeTrue();
        model.RequestQty.Should().Be(10m);
        model.ReceivedQty.Should().Be(3m);
        model.AuditTrail.Modified.UserId.Should().Be("GUDANG2");
        model.AuditTrail.Modified.Timestamp.Should().Be(t2);
    }
}
