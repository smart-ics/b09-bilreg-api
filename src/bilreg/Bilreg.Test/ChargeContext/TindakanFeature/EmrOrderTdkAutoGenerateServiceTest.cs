using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class EmrOrderTdkAutoGenerateServiceTest
{
    private readonly Mock<IEmrOrderTdkGateway> _gatewayMock = new();
    private readonly Mock<IRegRepo> _regRepoMock = new();
    private readonly Mock<IJaminanRepo> _jaminanRepoMock = new();
    private readonly Mock<ITindakanRepo> _tindakanRepoMock = new();
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly Mock<ITindakanTimelineRefreshPublisher> _publisherMock = new();
    private readonly Mock<ILogger<EmrOrderTdkAutoGenerateService>> _loggerMock = new();

    private EmrOrderTdkAutoGenerateService CreateSut() => new(
        _gatewayMock.Object,
        _regRepoMock.Object,
        _jaminanRepoMock.Object,
        _tindakanRepoMock.Object,
        _mediatorMock.Object,
        _publisherMock.Object,
        _loggerMock.Object);

    private static RegModel CreateReg(string regId = "REG01", string tipeJaminanId = "00000", bool isAktif = true)
    {
        var reg = new RegModel(
            regId,
            new DateOnly(2026, 12, 15),
            new AuditInfoType("tester", new DateTime(2026, 12, 15, 8, 0, 0)),
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            JenisRegEnum.RegJalan,
            new PasienReff("PAS01", "Pasien Tes", new DateOnly(1990, 1, 1), "L"),
            new TipeJaminanReff(tipeJaminanId, "Jaminan Tes"),
            PolisModel.Default.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            new PpaReff("DOK01", "dr. Spesialis"),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);

        if (!isAktif)
            reg.BatalBerobat("TEST", new DateTime(2026, 12, 15, 8, 5, 0));

        return reg;
    }

    private static JaminanType CreateJaminan(string jaminanId, string caraBayarDkId) =>
        new(
            jaminanId,
            $"Jaminan {caraBayarDkId}",
            true,
            AlamatType.Default,
            new CaraBayarDkType(caraBayarDkId, $"CaraBayar {caraBayarDkId}"),
            GroupJaminanType.Default.ToReff(),
            JaminanTipeTarifType.Default,
            JaminanRekeningType.Default,
            JaminanTipeBarangType.Default);

    private static EmrOrderTdkDto CreateOrder(string chartOrderId, params string[] itemIds) => new()
    {
        ChartId = "CH01",
        ChartOrderId = chartOrderId,
        RegId = "REG01",
        LayananId = "LAY01",
        DokterId = "DOK01",
        DokterName = "dr. Spesialis",
        Items = itemIds.Select(id => new EmrOrderTdkItemDto
        {
            ChartOrderItemId = id,
            TarifId = "TRF01",
            TarifName = "Tindakan A",
            Qty = 1,
            ImpleId = ""
        }).ToList()
    };

    [Theory]
    [InlineData("000", "1")]
    [InlineData("BPJ", "2A")]
    public async Task TryAutoGenerateByChartAsync_WhenUmumOrBpjs_ExecutesWithAutoOrdUserIdAndPublishesHint(
        string jaminanId,
        string caraBayarDkId)
    {
        var sut = CreateSut();
        var reg = CreateReg("REG01", $"{jaminanId}01");
        var jaminan = CreateJaminan(jaminanId, caraBayarDkId);
        var order = CreateOrder("CO01", "COI01");

        _gatewayMock
            .Setup(x => x.GetByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));
        _regRepoMock
            .Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG01")))
            .Returns(MayBe.From(reg));
        _jaminanRepoMock
            .Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == jaminanId)))
            .Returns(MayBe.From(jaminan));
        _tindakanRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG01"))
            .Returns([]);

        TdkCreateTindakanByOrderReq? capturedReq = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((r, _) =>
                capturedReq = (TdkCreateTindakanByOrderReq)r)
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK001"]));

        var result = await sut.TryAutoGenerateByChartAsync("CH01");

        result.AutoGeneratedOrderIds.Should().Equal("CO01");
        capturedReq.Should().NotBeNull();
        capturedReq!.UserId.Should().Be("AUTO-ORD");
        capturedReq.ChartOrderId.Should().Be("CO01");
        capturedReq.FilterChartOrderItemIds.Should().Equal("COI01");

        _publisherMock.Verify(
            x => x.PublishRefreshHint("REG01", "LAY01", "AutoGenerated", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TryAutoGenerateByChartAsync_WhenNonUmumAndNonBpjs_DoesNotAutoGenerate()
    {
        var sut = CreateSut();
        var reg = CreateReg("REG01", "ASR01");
        var jaminan = CreateJaminan("ASR", "3");
        var order = CreateOrder("CO01", "COI01");

        _gatewayMock
            .Setup(x => x.GetByChartAsync("CH01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));
        _regRepoMock
            .Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG01")))
            .Returns(MayBe.From(reg));
        _jaminanRepoMock
            .Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == "ASR")))
            .Returns(MayBe.From(jaminan));

        var result = await sut.TryAutoGenerateByChartAsync("CH01");

        result.AutoGeneratedOrderIds.Should().BeEmpty();
        _mediatorMock.Verify(
            x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _publisherMock.Verify(
            x => x.PublishRefreshHint(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TryAutoGenerateByRegAsync_WhenItemHasPriorVoid_NeverAutoGeneratesPriorVoidedItem()
    {
        var sut = CreateSut();
        var reg = CreateReg("REG01", "00000");
        var order = CreateOrder("CO01", "COI_VOID", "COI_NEW");

        _regRepoMock
            .Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG01")))
            .Returns(MayBe.From(reg));
        _jaminanRepoMock
            .Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == "000")))
            .Returns(MayBe.From(JaminanType.Umum));
        _gatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));
        _tindakanRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG01"))
            .Returns(["COI_VOID"]);

        TdkCreateTindakanByOrderReq? capturedReq = null;
        _mediatorMock
            .Setup(x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<TdkCreateTindakanByOrderResponse>, CancellationToken>((r, _) =>
                capturedReq = (TdkCreateTindakanByOrderReq)r)
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK002"]));

        var result = await sut.TryAutoGenerateByRegAsync("REG01");

        result.AutoGeneratedOrderIds.Should().Equal("CO01");
        capturedReq.Should().NotBeNull();
        capturedReq!.FilterChartOrderItemIds.Should().Equal("COI_NEW");
        capturedReq.FilterChartOrderItemIds.Should().NotContain("COI_VOID");
    }

    [Fact]
    public async Task TryAutoGenerateByRegAsync_WhenAllItemsHavePriorVoid_SkipsOrderCompletely()
    {
        var sut = CreateSut();
        var reg = CreateReg("REG01", "00000");
        var order = CreateOrder("CO01", "COI_VOID");

        _regRepoMock
            .Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG01")))
            .Returns(MayBe.From(reg));
        _jaminanRepoMock
            .Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == "000")))
            .Returns(MayBe.From(JaminanType.Umum));
        _gatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order]));
        _tindakanRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG01"))
            .Returns(["COI_VOID"]);

        var result = await sut.TryAutoGenerateByRegAsync("REG01");

        result.AutoGeneratedOrderIds.Should().BeEmpty();
        _mediatorMock.Verify(
            x => x.Send(It.IsAny<TdkCreateTindakanByOrderReq>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TryAutoGenerateByRegAsync_WhenOneOrderFails_LogsWarningAndContinuesOtherOrders()
    {
        var sut = CreateSut();
        var reg = CreateReg("REG01", "00000");
        var order1 = CreateOrder("CO01", "COI01");
        var order2 = CreateOrder("CO02", "COI02");

        _regRepoMock
            .Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG01")))
            .Returns(MayBe.From(reg));
        _jaminanRepoMock
            .Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == "000")))
            .Returns(MayBe.From(JaminanType.Umum));
        _gatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order1, order2]));
        _tindakanRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG01"))
            .Returns([]);

        _mediatorMock
            .Setup(x => x.Send(It.Is<TdkCreateTindakanByOrderReq>(r => r.ChartOrderId == "CO01"), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Tarif tidak aktif"));
        _mediatorMock
            .Setup(x => x.Send(It.Is<TdkCreateTindakanByOrderReq>(r => r.ChartOrderId == "CO02"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK002"]));

        var result = await sut.TryAutoGenerateByRegAsync("REG01");

        result.AutoGeneratedOrderIds.Should().Equal("CO02");
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("CO01")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task TryAutoGenerateByRegAsync_WhenLockTimesOut_LogsWarningSkipsOrderAndContinuesOthers()
    {
        var sut = CreateSut();
        var reg = CreateReg("REG01", "00000");
        var order1 = CreateOrder("CO01", "COI01");
        var order2 = CreateOrder("CO02", "COI02");

        _regRepoMock
            .Setup(x => x.LoadEntity(It.Is<IRegKey>(k => k.RegId == "REG01")))
            .Returns(MayBe.From(reg));
        _jaminanRepoMock
            .Setup(x => x.LoadEntity(It.Is<IJaminanKey>(k => k.JaminanId == "000")))
            .Returns(MayBe.From(JaminanType.Umum));
        _gatewayMock
            .Setup(x => x.ListByRegAsync("REG01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmrOrderTdkQueryResult(true, [order1, order2]));
        _tindakanRepoMock
            .Setup(x => x.ListPriorOrderItemIds("REG01"))
            .Returns([]);

        _mediatorMock
            .Setup(x => x.Send(It.Is<TdkCreateTindakanByOrderReq>(r => r.ChartOrderId == "CO01"), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("Lock timeout"));
        _mediatorMock
            .Setup(x => x.Send(It.Is<TdkCreateTindakanByOrderReq>(r => r.ChartOrderId == "CO02"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TdkCreateTindakanByOrderResponse(["TDK002"]));

        var result = await sut.TryAutoGenerateByRegAsync("REG01");

        result.AutoGeneratedOrderIds.Should().Equal("CO02");
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("CO01") && v.ToString()!.Contains("lock timeout", StringComparison.OrdinalIgnoreCase)),
                It.IsAny<TimeoutException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
