namespace Bilreg.Application.AdmisiRanapContext.Integration;

public interface IEmrOpnameRequestGateway
{
    Task RealizeAsync(string reffId, string fulfilledRegId, CancellationToken cancellationToken = default);
}
