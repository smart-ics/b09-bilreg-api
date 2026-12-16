using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Infrastructure.Shared.EmrOrderImpleFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Options;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace Bilreg.Test.Shared.EmrOrderImpleFeature;

public class EmrOrderTdkGatewayTest : IDisposable
{
    private readonly WireMockServer _server;
    private readonly EmrOrderTdkGateway _sut;

    public EmrOrderTdkGatewayTest()
    {
        _server = WireMockServer.Start();
        var emrOptions = Options.Create(new EmrOptions
        {
            BaseApiUrl = _server.Urls[0]
        });
        _sut = new EmrOrderTdkGateway(emrOptions, new RestClientFactory());
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    [Fact]
    public async Task ListByRegAsync_When200JSendOk_ReturnsOrdersWithItems()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/ByReg/RG001")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "status": "success",
                      "code": 200,
                      "data": [
                        {
                          "chartId": "CH001",
                          "chartOrderId": "CO001",
                          "reffId": "",
                          "regId": "RG001",
                          "layananId": "LY01",
                          "dokterId": "DR01",
                          "dokterName": "dr. Budi",
                          "items": [
                            {
                              "chartOrderItemId": "COI001",
                              "tarifId": "TR01",
                              "tarifName": "Konsultasi",
                              "qty": 1,
                              "keterangan": "Segera",
                              "impleId": ""
                            }
                          ]
                        }
                      ]
                    }
                    """));

        var result = await _sut.ListByRegAsync("RG001");

        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        result.Orders.Should().ContainSingle();
        result.Orders[0].ChartId.Should().Be("CH001");
        result.Orders[0].ChartOrderId.Should().Be("CO001");
        result.Orders[0].Items.Should().ContainSingle();
        result.Orders[0].Items[0].ChartOrderItemId.Should().Be("COI001");
        result.Orders[0].Items[0].TarifId.Should().Be("TR01");
    }

    [Fact]
    public async Task GetByChartAsync_WhenBaseUrlHasSubPath_PreservesSubPath()
    {
        _server
            .Given(Request.Create()
                .WithPath("/emr25api/api/Chart/OrderTindakan/ByChart/CH002")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"success","data":[{"chartId":"CH002","chartOrderId":"CO002","items":[]}]}"""));

        var sut = new EmrOrderTdkGateway(
            Options.Create(new EmrOptions { BaseApiUrl = $"{_server.Urls[0]}/emr25api" }),
            new RestClientFactory());

        var result = await sut.GetByChartAsync("CH002");

        result.Success.Should().BeTrue();
        result.Orders.Should().ContainSingle();
        result.Orders[0].ChartOrderId.Should().Be("CO002");
    }

    [Fact]
    public async Task ClaimAsync_When200Ok_ReturnsSuccessWithClaimedItems()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/Claim")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                    {
                      "status": "success",
                      "data": {
                        "chartId": "CH001",
                        "chartOrderId": "CO001",
                        "claimedItems": [
                          {
                            "chartOrderImpleId": "CI001",
                            "chartOrderItemId": "COI001",
                            "impleId": "TU00000001"
                          }
                        ]
                      }
                    }
                    """));

        var result = await _sut.ClaimAsync(
            "CH001",
            "CO001",
            [new EmrOrderTdkClaimItemReq("COI001", "TR01", "TU00000001")]);

        result.IsSuccess.Should().BeTrue();
        result.Status.Should().Be(EmrOrderTdkClaimStatus.Success);
        result.ClaimedItems.Should().ContainSingle();
        result.ClaimedItems![0].ImpleId.Should().Be("TU00000001");
    }

    [Fact]
    public async Task ClaimAsync_When409Conflict_ReturnsConflict()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/Claim")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(409)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"status":"fail","data":"Order sudah diklaim"}"""));

        var result = await _sut.ClaimAsync(
            "CH001",
            "CO001",
            [new EmrOrderTdkClaimItemReq("COI001", "TR01", "TU00000001")]);

        result.IsSuccess.Should().BeFalse();
        result.Status.Should().Be(EmrOrderTdkClaimStatus.Conflict);
        result.ErrorMessage.Should().Contain("Order sudah diklaim");
    }

    [Theory]
    [InlineData(404)]
    [InlineData(422)]
    public async Task ClaimAsync_When404Or422_ReturnsNotFound(int statusCode)
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/Claim")
                .UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(statusCode)
                .WithBody("""{"status":"fail","data":"Item tidak ditemukan"}"""));

        var result = await _sut.ClaimAsync(
            "CH001",
            "CO001",
            [new EmrOrderTdkClaimItemReq("COI001", "TR01", "TU00000001")]);

        result.IsSuccess.Should().BeFalse();
        result.Status.Should().Be(EmrOrderTdkClaimStatus.NotFound);
    }

    [Fact]
    public async Task ClaimAsync_WhenServerReturns500_ReturnsNetworkOrTimeoutError()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/Claim")
                .UsingPost())
            .RespondWith(Response.Create().WithStatusCode(500));

        var result = await _sut.ClaimAsync(
            "CH001",
            "CO001",
            [new EmrOrderTdkClaimItemReq("COI001", "TR01", "TU00000001")]);

        result.IsSuccess.Should().BeFalse();
        result.Status.Should().Be(EmrOrderTdkClaimStatus.NetworkOrTimeoutError);
    }

    [Fact]
    public async Task ClaimAsync_WhenBaseApiUrlEmpty_ReturnsNetworkOrTimeoutError()
    {
        var sut = new EmrOrderTdkGateway(
            Options.Create(new EmrOptions { BaseApiUrl = "" }),
            new RestClientFactory());

        var result = await sut.ClaimAsync(
            "CH001",
            "CO001",
            [new EmrOrderTdkClaimItemReq("COI001", "TR01", "TU00000001")]);

        result.IsSuccess.Should().BeFalse();
        result.Status.Should().Be(EmrOrderTdkClaimStatus.NetworkOrTimeoutError);
        result.ErrorMessage.Should().Contain("BaseApiUrl");
    }

    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    [InlineData(404)]
    public async Task DeleteImplementationAsync_When200Or204Or404_ReturnsIdempotentSuccess(int statusCode)
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/Implementation/TU00000001")
                .WithParam("chartOrderItemId", "COI001")
                .UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(statusCode));

        var result = await _sut.DeleteImplementationAsync("TU00000001", "COI001");

        result.Success.Should().BeTrue();
        result.ErrorMessage.Should().BeNull();
        _server.LogEntries.Should().ContainSingle();
    }

    [Fact]
    public async Task DeleteImplementationAsync_When500_ReturnsFailure()
    {
        _server
            .Given(Request.Create()
                .WithPath("/api/Chart/OrderTindakan/Implementation/TU00000001")
                .UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(500));

        var result = await _sut.DeleteImplementationAsync("TU00000001");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("500");
    }
}
