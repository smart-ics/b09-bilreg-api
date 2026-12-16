using System.Security.Cryptography;
using System.Text;
using Bilreg.Infrastructure.Shared.User;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace Bilreg.Test.Shared.UserFeature;

public class UsmanConsumerValidatorTest
{
    private static string Sha256UpperHex(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash);
    }

    [Fact]
    public async Task ValidateAsync_ValidSecret_ReturnsTrue()
    {
        // Arrange
        const string consId = "Emr2Api";
        const string secret = "super-secret-123";
        var dal = new Mock<IUsmanConsumerDal>();
        dal.Setup(x => x.GetSecretKeyHashAsync(consId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Sha256UpperHex(secret));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new UsmanConsumerValidator(dal.Object, cache);

        // Act
        var result = await sut.ValidateAsync(consId, secret);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task ValidateAsync_WrongSecret_ReturnsFalse()
    {
        // Arrange
        const string consId = "Emr2Api";
        var dal = new Mock<IUsmanConsumerDal>();
        dal.Setup(x => x.GetSecretKeyHashAsync(consId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Sha256UpperHex("correct-secret"));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new UsmanConsumerValidator(dal.Object, cache);

        // Act
        var result = await sut.ValidateAsync(consId, "wrong-secret");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateAsync_UnknownConsId_ReturnsFalse()
    {
        // Arrange
        var dal = new Mock<IUsmanConsumerDal>();
        dal.Setup(x => x.GetSecretKeyHashAsync("Unknown", It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new UsmanConsumerValidator(dal.Object, cache);

        // Act
        var result = await sut.ValidateAsync("Unknown", "any-secret");

        // Assert
        result.Should().BeFalse();
    }

    [Theory]
    [InlineData("", "secret")]
    [InlineData("   ", "secret")]
    [InlineData("Emr2Api", "")]
    [InlineData("Emr2Api", "   ")]
    public async Task ValidateAsync_EmptyInput_ReturnsFalseWithoutQueryingDal(string consId, string secret)
    {
        // Arrange
        var dal = new Mock<IUsmanConsumerDal>();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new UsmanConsumerValidator(dal.Object, cache);

        // Act
        var result = await sut.ValidateAsync(consId, secret);

        // Assert
        result.Should().BeFalse();
        dal.Verify(x => x.GetSecretKeyHashAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAsync_CalledTwiceWithinCacheWindow_QueriesDalOnceAndDoesNotCachePlaintext()
    {
        // Arrange
        const string consId = "Emr2Api";
        const string secret = "my-plaintext-secret";
        var expectedHash = Sha256UpperHex(secret);
        var dal = new Mock<IUsmanConsumerDal>();
        dal.Setup(x => x.GetSecretKeyHashAsync(consId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedHash);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sut = new UsmanConsumerValidator(dal.Object, cache);

        // Act
        var first = await sut.ValidateAsync(consId, secret);
        var second = await sut.ValidateAsync(consId, secret);

        // Assert
        first.Should().BeTrue();
        second.Should().BeTrue();
        dal.Verify(x => x.GetSecretKeyHashAsync(consId, It.IsAny<CancellationToken>()), Times.Once);

        cache.TryGetValue($"usman_consumer_hash:{consId}", out string? cachedValue).Should().BeTrue();
        cachedValue.Should().Be(expectedHash);
        cachedValue.Should().NotBe(secret);
    }
}
