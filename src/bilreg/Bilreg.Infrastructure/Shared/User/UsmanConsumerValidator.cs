using System.Security.Cryptography;
using System.Text;
using Bilreg.Application.Shared.User;
using Microsoft.Extensions.Caching.Memory;

namespace Bilreg.Infrastructure.Shared.User;

public class UsmanConsumerValidator : IUsmanConsumerValidator
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private const string CacheKeyPrefix = "usman_consumer_hash:";

    private readonly IUsmanConsumerDal _dal;
    private readonly IMemoryCache _cache;

    public UsmanConsumerValidator(IUsmanConsumerDal dal, IMemoryCache cache)
    {
        _dal = dal;
        _cache = cache;
    }

    public async Task<bool> ValidateAsync(string consId, string secretKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(consId) || string.IsNullOrWhiteSpace(secretKey))
            return false;

        var normalizedConsId = consId.Trim();
        var storedHash = await GetOrLoadHashAsync(normalizedConsId, cancellationToken);
        if (string.IsNullOrWhiteSpace(storedHash))
            return false;

        var computedHash = ComputeSha256UpperHex(secretKey);
        var computedBytes = Encoding.UTF8.GetBytes(computedHash);
        var storedBytes = Encoding.UTF8.GetBytes(storedHash.Trim().ToUpperInvariant());

        return CryptographicOperations.FixedTimeEquals(computedBytes, storedBytes);
    }

    private async Task<string?> GetOrLoadHashAsync(string consId, CancellationToken cancellationToken)
    {
        var cacheKey = $"{CacheKeyPrefix}{consId}";
        if (_cache.TryGetValue(cacheKey, out string? cachedHash) && !string.IsNullOrWhiteSpace(cachedHash))
            return cachedHash;

        var dbHash = await _dal.GetSecretKeyHashAsync(consId, cancellationToken);
        if (string.IsNullOrWhiteSpace(dbHash))
            return null;

        var normalizedHash = dbHash.Trim();
        _cache.Set(cacheKey, normalizedHash, CacheDuration);
        return normalizedHash;
    }

    private static string ComputeSha256UpperHex(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }
}
