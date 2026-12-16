using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class OrderTdkModelTests
{
    private static readonly string TestUserId = "TEST_USER";
    private static readonly DateTime TestDateTime = new DateTime(2023, 1, 1);

    [Fact]
    public void UT1_GivenValidParameters_WhenCreateWithTarif_ThenOrderTdkModelIsCreated()
    {
        // Arrange
        var pasien = CreateTestPasienModel();
        var dokter = CreateTestPpaType();
        var layanan = CreateTestLayananType();
        var tarif = CreateTestTarifType();

        // Act
        var result = OrderTdkModel.Create(pasien, dokter, layanan, tarif, TestUserId, DateTime.Now);

        // Assert
        result.Should().NotBeNull();
        result.OrderTdkId.Should().NotBeEmpty();
        result.OrderTdkDate.Should().BeCloseTo(DateTime.Now, TimeSpan.FromMinutes(1));
        result.Pasien.Should().BeEquivalentTo(pasien.ToReff());
        result.DokterOrder.Should().BeEquivalentTo(dokter.ToReff());
        result.Layanan.Should().BeEquivalentTo(layanan.ToReff());
        result.Tarif.Should().BeEquivalentTo(tarif.ToReff());
        result.Qty.Should().Be(1);
        result.ChartId.Should().BeEmpty();
        result.ChartOrderId.Should().BeEmpty();
        result.ReffId.Should().BeEmpty();
        result.NoUrut.Should().Be(0);
        result.StatusOrder.Should().Be(StatusOrderEnum.Ordered);
        result.AuditTrail.Created.UserId.Should().Be(TestUserId);
    }

    [Fact]
    public void UT2_GivenValidParameters_WhenCreateWithFreeTextOrder_ThenOrderTdkModelIsCreated()
    {
        // Arrange
        var pasien = CreateTestPasienModel();
        var dokter = CreateTestPpaType();
        var layanan = CreateTestLayananType();
        var freeTextOrder = "Test Free Text";

        // Act
        var result = OrderTdkModel.Create(pasien, dokter, layanan, freeTextOrder, TestUserId);

        // Assert
        result.Should().NotBeNull();
        result.OrderTdkId.Should().NotBeEmpty();
        result.FreeTextOrder.Should().Be(freeTextOrder);
        result.Tarif.Should().BeEquivalentTo(TarifType.Default.ToReff());
        result.Qty.Should().Be(1);
    }

    [Fact]
    public void UT3_GivenValidRegParameters_WhenCreateWithTarif_ThenOrderTdkModelIsCreated()
    {
        // Arrange
        var reg = CreateTestRegModel();
        var dokter = CreateTestPpaType();
        var layanan = CreateTestLayananType();
        var tarif = CreateTestTarifType();

        // Act
        var result = OrderTdkModel.Create(reg, dokter, layanan, tarif, TestUserId);

        // Assert
        result.Should().NotBeNull();
        result.Pasien.Should().BeEquivalentTo(reg.Pasien);
        result.Reg.Should().BeEquivalentTo(reg.ToReff());
        result.Qty.Should().Be(1);
    }

    [Fact]
    public void UT4_GivenValidRegParameters_WhenCreateWithFreeTextOrder_ThenOrderTdkModelIsCreated()
    {
        // Arrange
        var reg = CreateTestRegModel();
        var dokter = CreateTestPpaType();
        var layanan = CreateTestLayananType();
        var freeTextOrder = "Test Free Text";

        // Act
        var result = OrderTdkModel.Create(reg, dokter, layanan, freeTextOrder, TestUserId);

        // Assert
        result.Should().NotBeNull();
        result.FreeTextOrder.Should().Be(freeTextOrder);
        result.Pasien.Should().BeEquivalentTo(reg.Pasien);
        result.Qty.Should().Be(1);
    }

    [Fact]
    public void UT5_GivenNonDokterPpa_WhenCreate_ThenExceptionIsThrown()
    {
        // Arrange
        var pasien = CreateTestPasienModel();
        var nonDokter = CreateTestNonDokterPpaType();
        var layanan = CreateTestLayananType();
        var tarif = CreateTestTarifType();

        // Act & Assert
        Assert.Throws<Exception>(() => OrderTdkModel.Create(pasien, nonDokter, layanan, tarif, TestUserId));
    }

    [Fact]
    public void UT6_GivenNonAktifReg_WhenCreateWithTarif_ThenExceptionIsThrown()
    {
        // Arrange
        var nonAktifReg = CreateTestNonAktifRegModel();
        var dokter = CreateTestPpaType();
        var layanan = CreateTestLayananType();
        var tarif = CreateTestTarifType();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => OrderTdkModel.Create(nonAktifReg, dokter, layanan, tarif, TestUserId));
    }

    [Fact]
    public void UT7_GivenExistingOrderTdkModel_WhenExecute_ThenStatusIsExecuted()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        var userId = "EXECUTE_USER";

        // Act
        orderTdk.Execute(userId);

        // Assert
        orderTdk.StatusOrder.Should().Be(StatusOrderEnum.Executed);
        orderTdk.AuditTrail.Modified.UserId.Should().Be(userId);
    }

    [Fact]
    public void UT8_GivenExistingOrderTdkModel_WhenCancel_ThenStatusIsCancelled()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        var userId = "CANCEL_USER";

        // Act
        orderTdk.Cancel(userId);

        // Assert
        orderTdk.StatusOrder.Should().Be(StatusOrderEnum.Cancelled);
        orderTdk.AuditTrail.Voided.UserId.Should().Be(userId);
    }

    [Fact]
    public void UT9_GivenDefaultModel_WhenToReff_ThenOrderTindakanReffIsReturned()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;

        // Act
        var result = orderTdk.ToReff();

        // Assert
        result.Should().NotBeNull();
        result.OrderTdkId.Should().Be(orderTdk.OrderTdkId);
        result.OrderDate.Should().Be(orderTdk.OrderTdkDate);
        result.Tindakan.Should().BeEquivalentTo(orderTdk.Tarif);
    }

    [Fact]
    public void UT10_GivenValidParameters_WhenCreateFromEmr_ThenModelIsProperlyInitialized()
    {
        // Arrange
        var reg = CreateTestRegModel();
        var dokter = CreateTestPpaType();
        var layanan = CreateTestLayananType();
        var tarif = CreateTestTarifType();

        // Act
        var result = OrderTdkModel.CreateFromEmr(
            reg, dokter, layanan, tarif,
            qty: 3,
            keterangan: "Injeksi 3x sehari",
            chartId: "CHART01",
            chartOrderId: "CORD01",
            reffId: "KP01",
            noUrut: 1,
            userId: TestUserId,
            orderedAt: TestDateTime);

        // Assert
        result.Should().NotBeNull();
        result.OrderTdkId.Should().NotBeEmpty();
        result.OrderTdkDate.Should().Be(TestDateTime);
        result.Pasien.Should().BeEquivalentTo(reg.Pasien);
        result.Reg.Should().BeEquivalentTo(reg.ToReff());
        result.DokterOrder.Should().BeEquivalentTo(dokter.ToReff());
        result.Layanan.Should().BeEquivalentTo(layanan.ToReff());
        result.Tarif.Should().BeEquivalentTo(tarif.ToReff());
        result.Qty.Should().Be(3);
        result.FreeTextOrder.Should().Be("Injeksi 3x sehari");
        result.ChartId.Should().Be("CHART01");
        result.ChartOrderId.Should().Be("CORD01");
        result.ReffId.Should().Be("KP01");
        result.NoUrut.Should().Be(1);
        result.StatusOrder.Should().Be(StatusOrderEnum.Ordered);
        result.AuditTrail.Created.UserId.Should().Be(TestUserId);
    }

    [Fact]
    public void UT11_GivenOrderedModel_WhenUpdateFromEmr_ThenAttributesUpdated()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;

        // Act
        orderTdk.UpdateFromEmr(qty: 5, keterangan: "Updated note", userId: TestUserId, updatedAt: TestDateTime);

        // Assert
        orderTdk.Qty.Should().Be(5);
        orderTdk.FreeTextOrder.Should().Be("Updated note");
        orderTdk.AuditTrail.Modified.UserId.Should().Be(TestUserId);
        orderTdk.AuditTrail.Modified.Timestamp.Should().Be(TestDateTime);
    }

    [Fact]
    public void UT12_GivenExecutedModel_WhenUpdateFromEmr_ThenThrowsInvalidOperationException()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        orderTdk.Execute(TestUserId);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => orderTdk.UpdateFromEmr(qty: 2, keterangan: "Note", userId: TestUserId));
    }

    [Fact]
    public void UT13_GivenExecutedModel_WhenExecuteAgain_ThenThrowsInvalidOperationException()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        orderTdk.Execute(TestUserId);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => orderTdk.Execute(TestUserId));
    }

    [Fact]
    public void UT14_GivenExecutedModel_WhenReopen_ThenStatusReturnsToOrdered()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        orderTdk.Execute(TestUserId);
        orderTdk.StatusOrder.Should().Be(StatusOrderEnum.Executed);

        // Act
        orderTdk.Reopen("REOPEN_USER", TestDateTime);

        // Assert
        orderTdk.StatusOrder.Should().Be(StatusOrderEnum.Ordered);
        orderTdk.AuditTrail.Modified.UserId.Should().Be("REOPEN_USER");
        orderTdk.AuditTrail.Modified.Timestamp.Should().Be(TestDateTime);
    }

    [Fact]
    public void UT15_GivenOrderedModel_WhenReopen_ThenThrowsInvalidOperationException()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        orderTdk.StatusOrder.Should().Be(StatusOrderEnum.Ordered);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => orderTdk.Reopen(TestUserId));
    }

    [Fact]
    public void UT16_GivenExecutedModel_WhenCancel_ThenThrowsInvalidOperationException()
    {
        // Arrange
        var orderTdk = OrderTdkModel.Default;
        orderTdk.Execute(TestUserId);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => orderTdk.Cancel(TestUserId));
    }

    private static PasienModel CreateTestPasienModel()
        => PasienModel.Default;

    private static PpaType CreateTestPpaType()
    {
        var satTugasDokter = new SatTugasType("X","Y", ProfesiType.Dokter);
        var ppaSatTugasType = new PpaSatTugasType(satTugasDokter, true);
        var ppaDokter = new PpaType("A", "B", "C", SmfType.Default, GroupSpesialisType.Default,  
            [], [ppaSatTugasType], []);
        return ppaDokter;
    }

    private static PpaType CreateTestNonDokterPpaType()
    {
        var satTugasDokter = new SatTugasType("X","Y", ProfesiType.Perawat);
        var ppaSatTugasType = new PpaSatTugasType(satTugasDokter, true);
        var ppaNonDokter = new PpaType("A", "B", "C", SmfType.Default, GroupSpesialisType.Default,  
            [], [ppaSatTugasType], []);
        return ppaNonDokter;
        
    }
    private static LayananType CreateTestLayananType()
        => LayananType.Default;
    private static TarifType CreateTestTarifType()
        => TarifType.Default;
    private static RegModel CreateTestRegModel()
        => RegModel.Default;
    private static RegModel CreateTestNonAktifRegModel()
    {
        var reg = RegModel.Default;
        reg.BatalBerobat("TEST_USER", DateTime.Now);
        return reg;
    }
}
