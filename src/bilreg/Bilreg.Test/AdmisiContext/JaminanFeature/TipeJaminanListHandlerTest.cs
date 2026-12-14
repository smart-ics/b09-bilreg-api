using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature.JaminanAgg;
using FluentAssertions;
using Moq;
using Xunit;

namespace Bilreg.Test.AdmisiContext.JaminanFeature;

public class TipeJaminanListHandlerTest
{
    private readonly Mock<ITipeJaminanRepo> _tipeJaminanRepoMock = new();

    private TipeJaminanListHandler CreateSut() => new(_tipeJaminanRepoMock.Object);

    [Fact]
    public async Task Handle_WhenRepoReturnsItems_ShouldReturnAllItems()
    {
        // Arrange
        var expected = new List<TipeJaminanView>
        {
            new("00000", "Umum", "Umum", "Tunai"),
            new("JKN00", "BPJS Kesehatan", "JKN", "Asuransi")
        };
        _tipeJaminanRepoMock.Setup(x => x.ListData()).Returns(expected);
        var sut = CreateSut();

        // Act
        var actual = await sut.Handle(new TipeJaminanListQuery(), CancellationToken.None);

        // Assert
        actual.Should().BeEquivalentTo(expected);
        _tipeJaminanRepoMock.Verify(x => x.ListData(), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenRepoReturnsEmpty_ShouldReturnEmptyCollection()
    {
        // Arrange
        _tipeJaminanRepoMock.Setup(x => x.ListData()).Returns([]);
        var sut = CreateSut();

        // Act
        var actual = await sut.Handle(new TipeJaminanListQuery(), CancellationToken.None);

        // Assert
        actual.Should().BeEmpty();
        _tipeJaminanRepoMock.Verify(x => x.ListData(), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenRepoReturnsNull_ShouldReturnEmptyFallback()
    {
        // Arrange
        _tipeJaminanRepoMock.Setup(x => x.ListData()).Returns((IEnumerable<TipeJaminanView>)null!);
        var sut = CreateSut();

        // Act
        var actual = await sut.Handle(new TipeJaminanListQuery(), CancellationToken.None);

        // Assert
        actual.Should().BeEmpty();
        _tipeJaminanRepoMock.Verify(x => x.ListData(), Times.Once);
    }
}
