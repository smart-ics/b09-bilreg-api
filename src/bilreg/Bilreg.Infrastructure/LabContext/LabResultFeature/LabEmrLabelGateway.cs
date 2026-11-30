using System.Text.Json;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

/// <summary>
/// RestSharp adapter for pushing verified non-Oware lab results to <c>a054_emr25_api</c>
/// (<c>POST /api/Label/syncHasilLab</c>) using <see cref="EmrOptions"/>.
/// Enforces fail-closed configuration validation, explicit request timeout, and full
/// exception absorption into a structured <see cref="LabEmrLabelGatewayResult"/>.
/// </summary>
public class LabEmrLabelGateway : ILabEmrLabelGateway
{
    private const string SyncHasilLabResource = "api/Label/syncHasilLab";
    private const int DefaultTimeoutSeconds = 10;

    private static readonly JsonSerializerOptions JsonOption = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly EmrOptions _options;
    private readonly IRestClientFactory _restClientFactory;

    public LabEmrLabelGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory ?? throw new ArgumentNullException(nameof(restClientFactory));
    }

    public Task<LabEmrLabelGatewayResult> SyncHasilLab(
        LabEmrLabelSyncPayload payload,
        CancellationToken cancellationToken = default)
    {
        if (payload is null)
            return Task.FromResult(new LabEmrLabelGatewayResult(false, "Payload syncHasilLab kosong."));

        try
        {
            var json = JsonSerializer.Serialize(payload, JsonOption);
            return SyncHasilLab(json, cancellationToken);
        }
        catch (Exception ex)
        {
            return Task.FromResult(new LabEmrLabelGatewayResult(false, $"EMR syncHasilLab gagal: {ex.Message}"));
        }
    }

    public async Task<LabEmrLabelGatewayResult> SyncHasilLab(
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new LabEmrLabelGatewayResult(false, "Konfigurasi Emr:BaseApiUrl belum diisi.");

            if (string.IsNullOrWhiteSpace(payloadJson))
                return new LabEmrLabelGatewayResult(false, "Payload syncHasilLab kosong.");

            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);
            var restRequest = new RestRequest(SyncHasilLabResource, Method.Post)
                .AddStringBody(payloadJson, DataFormat.Json);
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecutePostAsync(restRequest, cancellationToken);
            if (!response.IsSuccessful)
                return new LabEmrLabelGatewayResult(false, DescribeHttpFailure(response));

            return new LabEmrLabelGatewayResult(true, null);
        }
        catch (Exception ex)
        {
            return new LabEmrLabelGatewayResult(false, $"EMR syncHasilLab gagal: {ex.Message}");
        }
    }

    private static string DescribeHttpFailure(RestResponse response)
    {
        var detail = !string.IsNullOrWhiteSpace(response.ErrorMessage)
            ? response.ErrorMessage
            : !string.IsNullOrWhiteSpace(response.Content)
                ? response.Content
                : response.StatusDescription;

        return $"EMR syncHasilLab gagal: HTTP {(int)response.StatusCode} {detail}".Trim();
    }
}
