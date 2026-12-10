using System.Net;
using System.Text.Json;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.Shared.EmrLabelFeature;

public class EmrLabelOutboundGateway : IEmrLabelOutboundGateway
{
    private const int DefaultTimeoutSeconds = 10;

    private readonly EmrOptions _options;
    private readonly IRestClientFactory _restClientFactory;

    public EmrLabelOutboundGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory ?? throw new ArgumentNullException(nameof(restClientFactory));
    }

    public async Task<EmrLabelGatewayResult> Send(
        string targetEndpoint,
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new EmrLabelGatewayResult(false, "Konfigurasi Emr:BaseApiUrl belum diisi.");

            if (string.IsNullOrWhiteSpace(payloadJson))
                return new EmrLabelGatewayResult(false, "Payload EMR label kosong.");

            var effectiveEndpoint = string.IsNullOrWhiteSpace(targetEndpoint)
                ? EmrLabelOutboundQueueModel.DefaultTargetEndpoint
                : targetEndpoint.Trim().TrimStart('/');

            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);
            var restRequest = new RestRequest(effectiveEndpoint, Method.Post)
                .AddStringBody(payloadJson, DataFormat.Json);
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecutePostAsync(restRequest, cancellationToken);
            if (!response.IsSuccessful)
                return new EmrLabelGatewayResult(false, DescribeHttpFailure(response));

            var labelId = TryExtractLabelId(response.Content);
            return new EmrLabelGatewayResult(true, null, labelId);
        }
        catch (Exception ex)
        {
            return new EmrLabelGatewayResult(false, $"EMR label gateway gagal: {ex.Message}");
        }
    }

    public async Task<EmrLabelGatewayResult> Delete(
        string targetEndpoint,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new EmrLabelGatewayResult(false, "Konfigurasi Emr:BaseApiUrl belum diisi.");

            if (string.IsNullOrWhiteSpace(targetEndpoint))
                return new EmrLabelGatewayResult(false, "Target endpoint DELETE EMR label kosong.");

            var effectiveEndpoint = targetEndpoint.Trim().TrimStart('/');
            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);
            var restRequest = new RestRequest(effectiveEndpoint, Method.Delete);
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecuteAsync(restRequest, cancellationToken);
            if (response.StatusCode is HttpStatusCode.OK
                or HttpStatusCode.NoContent
                or HttpStatusCode.NotFound)
                return new EmrLabelGatewayResult(true, null, null);

            return new EmrLabelGatewayResult(false, DescribeHttpFailure(response));
        }
        catch (Exception ex)
        {
            return new EmrLabelGatewayResult(false, $"EMR label gateway gagal: {ex.Message}");
        }
    }

    private static string? TryExtractLabelId(string? responseContent)
    {
        if (string.IsNullOrWhiteSpace(responseContent))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(responseContent);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!TryGetPropertyIgnoreCase(doc.RootElement, "data", out var dataElement)
                || dataElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!TryGetPropertyIgnoreCase(dataElement, "labelId", out var labelIdElement)
                || labelIdElement.ValueKind != JsonValueKind.String)
                return null;

            var labelId = labelIdElement.GetString();
            return string.IsNullOrWhiteSpace(labelId) ? null : labelId;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetPropertyIgnoreCase(
        JsonElement obj,
        string propertyName,
        out JsonElement value)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string DescribeHttpFailure(RestResponse response)
    {
        var detail = !string.IsNullOrWhiteSpace(response.ErrorMessage)
            ? response.ErrorMessage
            : !string.IsNullOrWhiteSpace(response.Content)
                ? response.Content
                : response.StatusDescription;

        return $"EMR label gateway gagal: HTTP {(int)response.StatusCode} {detail}".Trim();
    }
}
