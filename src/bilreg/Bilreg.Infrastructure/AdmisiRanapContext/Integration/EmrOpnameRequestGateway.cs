using Bilreg.Application.AdmisiRanapContext.Integration;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.AdmisiRanapContext.Integration;

public class EmrOpnameRequestGateway : IEmrOpnameRequestGateway
{
    private const string RealizeRoute = "/api/Chart/OpnameRequest/Realize";
    private const int DefaultTimeoutSeconds = 10;

    private readonly EmrOptions _options;
    private readonly ILogger<EmrOpnameRequestGateway> _logger;

    public EmrOpnameRequestGateway(
        IOptions<EmrOptions> options,
        ILogger<EmrOpnameRequestGateway> logger)
    {
        _options = options?.Value ?? new EmrOptions();
        _logger = logger;
    }

    public async Task RealizeAsync(
        string reffId,
        string fulfilledRegId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
        {
            _logger.LogWarning(
                "Emr:BaseApiUrl is empty. Skipping EMR OpnameRequest Realize for ReffId={ReffId}, FulfilledRegId={FulfilledRegId}.",
                reffId,
                fulfilledRegId);
            return;
        }

        try
        {
            using var client = new RestClient(_options.BaseApiUrl.TrimEnd('/'));
            var request = new RestRequest(RealizeRoute, Method.Patch)
                .AddJsonBody(new
                {
                    reffId,
                    fulfilledRegId
                });
            request.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecuteAsync(request, cancellationToken);
            if (!response.IsSuccessful)
            {
                _logger.LogWarning(
                    "EMR OpnameRequest Realize failed for ReffId={ReffId}, FulfilledRegId={FulfilledRegId}. Status={StatusCode}, Content={Content}, Error={ErrorMessage}",
                    reffId,
                    fulfilledRegId,
                    (int)response.StatusCode,
                    response.Content,
                    response.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "EMR OpnameRequest Realize exception for ReffId={ReffId}, FulfilledRegId={FulfilledRegId}.",
                reffId,
                fulfilledRegId);
        }
    }
}
