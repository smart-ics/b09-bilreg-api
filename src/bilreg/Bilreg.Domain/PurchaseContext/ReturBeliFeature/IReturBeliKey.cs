namespace Bilreg.Domain.PurchaseContext.ReturBeliFeature;

public interface IReturBeliKey
{
    string ReturBeliId { get; }
}

public record ReturBeliKey(string ReturBeliId) : IReturBeliKey;
