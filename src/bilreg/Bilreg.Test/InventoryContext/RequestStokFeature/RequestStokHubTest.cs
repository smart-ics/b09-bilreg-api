using Bilreg.Api.Configurations;
using Bilreg.Api.Hubs;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moq;
using Xunit;

namespace Bilreg.Test.InventoryContext.RequestStokFeature;

public class RequestStokHubTest
{
    [Fact]
    public void Contracts_ExposeStableHubPathGroupsAndEventName()
    {
        RequestStokContracts.HubPath.Should().Be("/hubs/request-stok");
        RequestStokContracts.NotifyRequestStokRefreshEvent.Should().Be("NotifyRequestStokRefresh");
        RequestStokContracts.WarehouseAllGroup.Should().Be("warehouse:all");
        RequestStokContracts.LayananGroup("LY01").Should().Be("layanan:LY01");
    }

    [Fact]
    public async Task Notifier_SendsHintToLayananAndWarehouseGroups()
    {
        var layananProxy = new Mock<IClientProxy>();
        layananProxy
            .Setup(x => x.SendCoreAsync(
                RequestStokContracts.NotifyRequestStokRefreshEvent,
                It.Is<object[]>(args => MatchesHint(args, "LY01", "SubmitBatch")),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var warehouseProxy = new Mock<IClientProxy>();
        warehouseProxy
            .Setup(x => x.SendCoreAsync(
                RequestStokContracts.NotifyRequestStokRefreshEvent,
                It.Is<object[]>(args => MatchesHint(args, "LY01", "SubmitBatch")),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.Group(RequestStokContracts.LayananGroup("LY01"))).Returns(layananProxy.Object).Verifiable();
        clients.Setup(x => x.Group(RequestStokContracts.WarehouseAllGroup)).Returns(warehouseProxy.Object).Verifiable();

        var hubContext = new Mock<IHubContext<RequestStokHub>>();
        hubContext.Setup(x => x.Clients).Returns(clients.Object);

        var sut = new SignalRRequestStokRefreshNotifier(
            hubContext.Object,
            NullLogger<SignalRRequestStokRefreshNotifier>.Instance);

        await sut.NotifyRefreshAsync("LY01", "SubmitBatch");

        clients.Verify();
        layananProxy.Verify();
        warehouseProxy.Verify();
    }

    [Fact]
    public async Task Notifier_WhenTransportFails_SwallowsException()
    {
        var proxy = new Mock<IClientProxy>();
        proxy
            .Setup(x => x.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Transport failure"));

        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.Group(It.IsAny<string>())).Returns(proxy.Object);

        var hubContext = new Mock<IHubContext<RequestStokHub>>();
        hubContext.Setup(x => x.Clients).Returns(clients.Object);

        var sut = new SignalRRequestStokRefreshNotifier(
            hubContext.Object,
            NullLogger<SignalRRequestStokRefreshNotifier>.Instance);

        var act = () => sut.NotifyRefreshAsync("LY01", "Close");
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Hub_SubscribeAndUnsubscribeMethods_ManageExpectedGroups()
    {
        var groups = new Mock<IGroupManager>();
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns("conn-1");

        var hub = new TestableRequestStokHub(null)
        {
            Groups = groups.Object,
            Context = context.Object
        };

        await hub.SubscribeLayanan("LY01");
        await hub.UnsubscribeLayanan("LY01");
        await hub.SubscribeWarehouse();
        await hub.UnsubscribeWarehouse();

        groups.Verify(x => x.AddToGroupAsync("conn-1", "layanan:LY01", It.IsAny<CancellationToken>()), Times.Once);
        groups.Verify(x => x.RemoveFromGroupAsync("conn-1", "layanan:LY01", It.IsAny<CancellationToken>()), Times.Once);
        groups.Verify(x => x.AddToGroupAsync("conn-1", "warehouse:all", It.IsAny<CancellationToken>()), Times.Once);
        groups.Verify(x => x.RemoveFromGroupAsync("conn-1", "warehouse:all", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Hub_OnConnectedAsync_WithQueryParams_JoinsLayananAndWarehouseGroups()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Query = new QueryCollection(new Dictionary<string, StringValues>
        {
            ["layananId"] = "LY02",
            ["warehouse"] = "true"
        });

        var groups = new Mock<IGroupManager>();
        var context = new Mock<HubCallerContext>();
        context.Setup(x => x.ConnectionId).Returns("conn-2");

        var hub = new TestableRequestStokHub(httpContext)
        {
            Groups = groups.Object,
            Context = context.Object
        };

        await hub.OnConnectedAsync();

        groups.Verify(x => x.AddToGroupAsync("conn-2", "layanan:LY02", It.IsAny<CancellationToken>()), Times.Once);
        groups.Verify(x => x.AddToGroupAsync("conn-2", "warehouse:all", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("/hubs/request-stok")]
    [InlineData("/hubs/request-stok/negotiate")]
    public async Task AuthEvents_OnMessageReceived_ExtractsAccessTokenForRequestStokHub(string path)
    {
        var options = BuildJwtBearerOptions();

        var httpContext = CreateHubHttpContext(path, "?access_token=token-123");
        var context = new MessageReceivedContext(
            httpContext,
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                JwtBearerDefaults.AuthenticationScheme,
                typeof(JwtBearerHandler)),
            options);

        await options.Events!.OnMessageReceived(context);

        context.Token.Should().Be("token-123");
    }

    [Fact]
    public async Task AuthEvents_OnMessageReceived_IgnoresAccessTokenForNonHubPath()
    {
        var options = BuildJwtBearerOptions();

        var httpContext = CreateHubHttpContext("/api/tatarekening/verify", "?access_token=token-123");
        var context = new MessageReceivedContext(
            httpContext,
            new AuthenticationScheme(
                JwtBearerDefaults.AuthenticationScheme,
                JwtBearerDefaults.AuthenticationScheme,
                typeof(JwtBearerHandler)),
            options);

        await options.Events!.OnMessageReceived(context);

        context.Token.Should().BeNull();
    }

    private static JwtBearerOptions BuildJwtBearerOptions()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Jwt:Key", "12345678901234567890123456789012" },
                { "Jwt:Issuer", "TestIssuer" },
                { "Jwt:Audience", "TestAudience" },
                { "AdmissionQueueApi:SignalRRefreshEnabled", "false" }
            })
            .Build();

        services.AddLogging();
        services.AddPresentation(configuration);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
    }

    private static DefaultHttpContext CreateHubHttpContext(string path, string queryString)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;
        httpContext.Request.QueryString = new QueryString(queryString);
        return httpContext;
    }

    private static bool MatchesHint(object[] args, string expectedLayananId, string expectedReason) =>
        args.Length == 1 &&
        args[0] is RequestStokRefreshHint hint &&
        hint.LayananId == expectedLayananId &&
        hint.Reason == expectedReason;

    private sealed class TestableRequestStokHub(HttpContext? httpContext) : RequestStokHub
    {
        protected override HttpContext? GetCallerHttpContext() => httpContext;
    }
}
