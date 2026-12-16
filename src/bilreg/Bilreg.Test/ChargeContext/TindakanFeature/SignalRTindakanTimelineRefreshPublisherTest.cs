using Bilreg.Api.Configurations;
using Bilreg.Api.SignalR;
using Bilreg.Application.ChargeContext.TindakanFeature;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class SignalRTindakanTimelineRefreshPublisherTest
{
    [Fact]
    public void RefreshContract_IsStable()
    {
        TindakanTimelineRefreshContracts.HubPath.Should().Be("/hubs/admission-queue");
        TindakanTimelineRefreshContracts.RefreshHintEvent.Should().Be("TindakanTimelineRefreshHint");
    }

    [Fact]
    public async Task PublishRefreshHint_SendsTindakanTimelineRefreshHint()
    {
        var clientProxy = new Mock<IClientProxy>();
        clientProxy
            .Setup(x => x.SendCoreAsync(
                TindakanTimelineRefreshContracts.RefreshHintEvent,
                It.Is<object[]>(args => MatchesHint(args, "REG-01", "LYN-01", "OrderExecuted")),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var sut = CreateSut(clientProxy);

        await sut.PublishRefreshHint("REG-01", "LYN-01", "OrderExecuted", CancellationToken.None);

        clientProxy.Verify();
    }

    [Fact]
    public async Task PublishRefreshHint_WhenTransportFails_DoesNotThrow()
    {
        var clientProxy = new Mock<IClientProxy>();
        clientProxy
            .Setup(x => x.SendCoreAsync(
                It.IsAny<string>(),
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("transport unavailable"));

        var sut = CreateSut(clientProxy);

        var act = async () => await sut.PublishRefreshHint("REG-01", "LYN-01", "OrderExecuted", CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Theory]
    [InlineData(true, typeof(SignalRTindakanTimelineRefreshPublisher))]
    [InlineData(false, typeof(NullTindakanTimelineRefreshPublisher))]
    public void ServiceRegistration_ResolvesExpectedPublisherBasedOnOptions(bool signalREnabled, Type expectedType)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSignalR();
        services.AddSingleton(Options.Create(new AdmissionQueueApiOptions
        {
            SignalRRefreshEnabled = signalREnabled
        }));

        services.AddScoped<ITindakanTimelineRefreshPublisher>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AdmissionQueueApiOptions>>().Value;
            if (!options.SignalRRefreshEnabled)
                return new NullTindakanTimelineRefreshPublisher();
            return ActivatorUtilities.CreateInstance<SignalRTindakanTimelineRefreshPublisher>(sp);
        });

        using var provider = services.BuildServiceProvider();
        var publisher = provider.GetRequiredService<ITindakanTimelineRefreshPublisher>();

        publisher.Should().BeOfType(expectedType);
    }

    private static bool MatchesHint(object[] args, string expectedRegId, string expectedLayananId, string expectedReason)
    {
        if (args.Length != 1)
            return false;
        var hint = args[0] as TindakanTimelineRefreshHint;
        return hint is not null
            && hint.RegId == expectedRegId
            && hint.LayananId == expectedLayananId
            && hint.Reason == expectedReason;
    }

    private static SignalRTindakanTimelineRefreshPublisher CreateSut(Mock<IClientProxy> clientProxy)
    {
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.All).Returns(clientProxy.Object);
        var hubContext = new Mock<IHubContext<AdmissionQueueRefreshHub>>();
        hubContext.Setup(x => x.Clients).Returns(clients.Object);
        return new SignalRTindakanTimelineRefreshPublisher(
            hubContext.Object,
            NullLogger<SignalRTindakanTimelineRefreshPublisher>.Instance);
    }
}
