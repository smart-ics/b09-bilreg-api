namespace Bilreg.Application.Shared.User;

public interface IUsmanConsumerValidator
{
    Task<bool> ValidateAsync(string consId, string secretKey, CancellationToken cancellationToken = default);
}
