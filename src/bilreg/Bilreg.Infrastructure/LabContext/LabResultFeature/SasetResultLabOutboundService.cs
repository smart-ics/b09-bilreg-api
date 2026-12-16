using System.Net;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public class SasetResultLabOutboundService : ISasetResultLabOutboundService
{
    private const int DefaultTimeoutSeconds = 10;

    private static readonly string[] StageResourceTypes =
    [
        "ServiceRequest",
        "Specimen",
        "ObservationLab",
        "DiagnosticReport"
    ];

    private readonly SasetOptions _options;
    private readonly IRestClientFactory _restClientFactory;

    public SasetResultLabOutboundService(
        IOptions<SasetOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new SasetOptions();
        _restClientFactory = restClientFactory ?? throw new ArgumentNullException(nameof(restClientFactory));
    }

    public async Task<SasetStageResult> StageLabResultAsync(
        string icsId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new SasetStageResult(false, "Konfigurasi Saset:BaseApiUrl belum diisi.");

            if (string.IsNullOrWhiteSpace(icsId))
                return new SasetStageResult(false, "icsId kosong untuk staging SatuSehat.");

            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);

            foreach (var resourceType in StageResourceTypes)
            {
                var restRequest = new RestRequest("api/Stage", Method.Post)
                    .AddJsonBody(new { resourceType, icsId });
                restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

                var response = await client.ExecutePostAsync(restRequest, cancellationToken);
                if (response.StatusCode != HttpStatusCode.OK && !response.IsSuccessful)
                {
                    var detail = string.IsNullOrWhiteSpace(response.ErrorMessage)
                        ? $"HTTP {(int)response.StatusCode} ({response.StatusCode})"
                        : response.ErrorMessage;
                    return new SasetStageResult(false, $"Staging {resourceType} gagal: {detail}");
                }
            }

            return new SasetStageResult(true);
        }
        catch (Exception ex)
        {
            return new SasetStageResult(false, $"Staging SatuSehat gagal: {ex.Message}");
        }
    }
}
