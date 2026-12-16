using System.Text;
using Bilreg.Api.Configurations;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Moq;

namespace Bilreg.Test.Shared;

public class ErrorHandlerMiddlewareHasStartedTest
{
    [Fact]
    public async Task Invoke_WhenNextThrowsAndResponseHasStarted_RethrowsOriginalExceptionWithoutModifyingHeaders()
    {
        // Arrange
        var originalException = new InvalidOperationException("Challenge failed after response started.");
        var responseHeaders = new HeaderDictionary();
        var responseFeature = new Mock<IHttpResponseFeature>();
        responseFeature.SetupGet(x => x.HasStarted).Returns(true);
        responseFeature.SetupGet(x => x.Headers).Returns(responseHeaders);
        responseFeature.SetupSet(x => x.StatusCode = It.IsAny<int>())
            .Throws(new InvalidOperationException("Headers are read-only, response has already started."));

        var responseBodyFeature = new Mock<IHttpResponseBodyFeature>();
        responseBodyFeature.SetupGet(x => x.Stream).Returns(new MemoryStream());

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/Tindakan/order/sync-emr";
        context.Features.Set(responseFeature.Object);
        context.Features.Set(responseBodyFeature.Object);

        var logger = new Mock<ILogger<ErrorHandlerMiddleware>>();
        RequestDelegate next = _ => throw originalException;
        var middleware = new ErrorHandlerMiddleware(next, logger.Object);

        // Act
        var act = async () => await middleware.Invoke(context);

        // Assert
        var thrown = await act.Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Should().BeSameAs(originalException);
        responseHeaders.ContainsKey("Content-Type").Should().BeFalse();
        responseFeature.VerifySet(x => x.StatusCode = It.IsAny<int>(), Times.Never);
        logger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("POST") && v.ToString()!.Contains("/api/Tindakan/order/sync-emr")),
                originalException,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task Invoke_WhenNextThrowsAndResponseHasNotStarted_WritesErrorJsonResponse()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/Tindakan/order/sync-emr";
        var responseStream = new MemoryStream();
        context.Response.Body = responseStream;

        var logger = new Mock<ILogger<ErrorHandlerMiddleware>>();
        RequestDelegate next = _ => throw new KeyNotFoundException("Order tidak ditemukan");
        var middleware = new ErrorHandlerMiddleware(next, logger.Object);

        // Act
        await middleware.Invoke(context);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        context.Response.ContentType.Should().StartWith("application/json");
        responseStream.Position = 0;
        var body = Encoding.UTF8.GetString(responseStream.ToArray());
        body.Should().Contain("AQ_RESOURCE_NOT_FOUND");
        body.Should().Contain("Order tidak ditemukan");
    }
}
