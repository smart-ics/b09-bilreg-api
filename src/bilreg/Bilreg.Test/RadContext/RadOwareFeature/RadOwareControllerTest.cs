using Bilreg.Api.Controllers.RadContext;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Application.RadContext.RadOwareFeature.UseCases;
using Bilreg.Infrastructure.LabContext.LabOwareFeature;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Nuna.Lib.ActionResultHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadOwareFeature;

public class RadOwareControllerTest
{
    private readonly Mock<IMediator> _mediatorMock = new();
    private readonly RadOwareController _sut;

    public RadOwareControllerTest()
    {
        _sut = new RadOwareController(_mediatorMock.Object);
    }

    [Theory]
    [InlineData("http://localhost:5255", true)]
    [InlineData("", false)]
    public void GetStatus_ReturnsConfiguredState(string baseUrl, bool expected)
    {
        var options = Options.Create(new OwareOptions { BaseUrl = baseUrl });
        var result = _sut.GetStatus(options);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var jsend = okResult.Value.Should().BeOfType<JSendOk>().Subject;
        var data = jsend.data.Should().BeOfType<RadOwareStatusResponse>().Subject;
        data.IsActive.Should().Be(expected);
    }

    [Fact]
    public async Task Worklist_SendsQueryAndReturnsOk()
    {
        var expected = new List<RadOwareQueueWorklistView>();
        _mediatorMock.Setup(x => x.Send(It.IsAny<RadOwareQueueWorklistQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.Worklist(0, "RAD", null, null);

        result.Should().BeOfType<OkObjectResult>();
        _mediatorMock.Verify(x => x.Send(
            It.Is<RadOwareQueueWorklistQuery>(q => q.QueueStatus == 0 && q.SearchTerm == "RAD"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Enqueue_SendsCmdAndReturnsOk()
    {
        var cmd = new RadOwareQueueEnqueueCmd("RDO1", "USER1");
        _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RadOwareQueueEnqueueResponse("ROQ1"));

        var result = await _sut.Enqueue(cmd);

        result.Should().BeOfType<OkObjectResult>();
        _mediatorMock.Verify(x => x.Send(cmd, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Retry_SendsCmdAndReturnsOk()
    {
        var cmd = new RadOwareRetryCmd("ROQ1", "USER1");
        _mediatorMock.Setup(x => x.Send(cmd, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RadOwareRetryResponse("ROQ1", 0, true));

        var result = await _sut.Retry(cmd);

        result.Should().BeOfType<OkObjectResult>();
        _mediatorMock.Verify(x => x.Send(cmd, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Process_SendsCmdAndReturnsOk()
    {
        _mediatorMock.Setup(x => x.Send(It.IsAny<RadOwareQueueProcessCmd>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RadOwareProcessBatchResult(1, 1, 0));

        var result = await _sut.Process(10, "USER1");

        result.Should().BeOfType<OkObjectResult>();
        _mediatorMock.Verify(x => x.Send(
            It.Is<RadOwareQueueProcessCmd>(c => c.BatchSize == 10 && c.UserId == "USER1"),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
