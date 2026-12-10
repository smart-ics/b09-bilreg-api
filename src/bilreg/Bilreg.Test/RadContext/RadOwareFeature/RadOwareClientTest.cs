using System.Net;
using System.Text;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Infrastructure.LabContext.LabOwareFeature;
using Bilreg.Infrastructure.RadContext.RadOwareFeature;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Bilreg.Test.RadContext.RadOwareFeature;

public class RadOwareClientTest
{
    private sealed class FakeHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request, cancellationToken);
    }

    private static IOptions<OwareOptions> CreateOptions(
        string baseUrl = "http://localhost:5255",
        string endpoint = "/api/order/pacs",
        int timeoutSeconds = 10)
        => Options.Create(new OwareOptions
        {
            BaseUrl = baseUrl,
            OrderPacsEndpoint = endpoint,
            TimeoutSeconds = timeoutSeconds,
            MaxRetryCount = 3
        });

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void SendOrder_WhenPayloadIsEmpty_ReturnsFailureWithoutSending(string? payload)
    {
        var called = false;
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            called = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var httpClient = new HttpClient(handler);
        var sut = new RadOwareClient(httpClient, CreateOptions());

        var result = sut.SendOrder(payload!);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Payload is empty");
        called.Should().BeFalse();
    }

    [Fact]
    public void SendOrder_WhenBaseUrlIsEmpty_ReturnsFailureWithoutSending()
    {
        var called = false;
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            called = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var httpClient = new HttpClient(handler);
        var sut = new RadOwareClient(httpClient, CreateOptions(baseUrl: ""));

        var result = sut.SendOrder("{\"orderId\":\"RDO001\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("BaseUrl is not configured");
        called.Should().BeFalse();
    }

    [Fact]
    public void SendOrder_When200OkWithListTarifAccessionNumber_ReturnsSuccessWithAccessionNo()
    {
        HttpRequestMessage? capturedRequest = null;
        var jsonResponse = """
        {
            "status": "success",
            "data": {
                "orderId": "OW-PACS-01",
                "orderStatus": 1,
                "listTarif": [
                    {
                        "tarifId": "TRF01",
                        "tarifName": "Thorax AP",
                        "modality": "CR",
                        "accessionNumber": "ACC-2026-0001"
                    }
                ]
            }
        }
        """;

        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            capturedRequest = req;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
            });
        });
        using var httpClient = new HttpClient(handler);
        var sut = new RadOwareClient(httpClient, CreateOptions());

        var result = sut.SendOrder("{\"orderId\":\"RDO001\"}");

        result.Success.Should().BeTrue();
        result.AccessionNo.Should().Be("ACC-2026-0001");
        result.ErrorMessage.Should().BeNull();
        capturedRequest!.RequestUri!.ToString().Should().Be("http://localhost:5255/api/order/pacs");
        capturedRequest.Method.Should().Be(HttpMethod.Post);
    }

    [Fact]
    public void SendOrder_When200OkWithDataSuccessFalse_ReturnsFailure()
    {
        var jsonResponse = """
        {
            "status": "success",
            "data": {
                "success": false,
                "message": "PACS gateway offline"
            }
        }
        """;

        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
            }));
        using var httpClient = new HttpClient(handler);
        var sut = new RadOwareClient(httpClient, CreateOptions());

        var result = sut.SendOrder("{\"orderId\":\"RDO002\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Be("PACS gateway offline");
    }

    [Fact]
    public void SendOrder_When500Error_TruncatesTo200Chars()
    {
        var longBody = new string('X', 500);
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent(longBody, Encoding.UTF8, "text/plain")
            }));
        using var httpClient = new HttpClient(handler);
        var sut = new RadOwareClient(httpClient, CreateOptions());

        var result = sut.SendOrder("{\"orderId\":\"RDO003\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNull();
        result.ErrorMessage!.Length.Should().BeLessThanOrEqualTo(200);
    }

    [Fact]
    public void SendOrder_WhenTimeout_ReturnsTimeoutFailure()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            throw new OperationCanceledException("Timeout"));
        using var httpClient = new HttpClient(handler);
        var sut = new RadOwareClient(httpClient, CreateOptions(timeoutSeconds: 5));

        var result = sut.SendOrder("{\"orderId\":\"RDO004\"}");

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("timeout");
    }

    [Fact]
    public void SendOrder_UsingIHttpClientFactory_UsesOwareClient()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":\"success\",\"data\":{\"accessionNo\":\"ACC-99\"}}", Encoding.UTF8, "application/json")
            }));
        using var httpClient = new HttpClient(handler);
        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(x => x.CreateClient(RadOwareClient.HttpClientName)).Returns(httpClient);

        var sut = new RadOwareClient(factoryMock.Object, CreateOptions());
        var result = sut.SendOrder("{\"orderId\":\"RDO005\"}");

        result.Success.Should().BeTrue();
        result.AccessionNo.Should().Be("ACC-99");
        factoryMock.Verify(x => x.CreateClient(RadOwareClient.HttpClientName), Times.Once);
    }

    [Fact]
    public void ServiceCollection_CanResolve_IRadOwareClient_WithoutAmbiguity()
    {
        var services = new ServiceCollection();
        services.AddHttpClient();
        services.Configure<OwareOptions>(opt => opt.BaseUrl = "http://localhost:5255");
        services.AddScoped<IRadOwareClient, RadOwareClient>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<IRadOwareClient>();
        client.Should().BeOfType<RadOwareClient>();
        client.IsActive.Should().BeTrue();
    }
}
