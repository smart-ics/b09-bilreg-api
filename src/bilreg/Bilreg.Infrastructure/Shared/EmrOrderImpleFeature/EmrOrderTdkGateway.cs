using System.Net;
using System.Text.Json;
using Bilreg.Application.Shared.EmrOrderImpleFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.Shared.EmrOrderImpleFeature;

public class EmrOrderTdkGateway : IEmrOrderTdkGateway
{
    private const int DefaultTimeoutSeconds = 10;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly EmrOptions _options;
    private readonly IRestClientFactory _restClientFactory;

    public EmrOrderTdkGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory ?? throw new ArgumentNullException(nameof(restClientFactory));
    }

    public async Task<EmrOrderTdkQueryResult> ListByRegAsync(
        string regId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return new EmrOrderTdkQueryResult(false, [], "RegId kosong.");

        var endpoint = $"api/Chart/OrderTindakan/ByReg/{Uri.EscapeDataString(regId.Trim())}";
        return await ExecuteQueryAsync(endpoint, cancellationToken);
    }

    public async Task<EmrOrderTdkQueryResult> GetByChartAsync(
        string chartId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(chartId))
            return new EmrOrderTdkQueryResult(false, [], "ChartId kosong.");

        var endpoint = $"api/Chart/OrderTindakan/ByChart/{Uri.EscapeDataString(chartId.Trim())}";
        return await ExecuteQueryAsync(endpoint, cancellationToken);
    }

    public async Task<EmrOrderTdkClaimResult> ClaimAsync(
        string chartId,
        string chartOrderId,
        IReadOnlyCollection<EmrOrderTdkClaimItemReq> items,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new EmrOrderTdkClaimResult(
                    EmrOrderTdkClaimStatus.NetworkOrTimeoutError,
                    "Konfigurasi Emr:BaseApiUrl belum diisi.");

            if (string.IsNullOrWhiteSpace(chartId)
                || string.IsNullOrWhiteSpace(chartOrderId)
                || items is null
                || items.Count == 0)
            {
                return new EmrOrderTdkClaimResult(
                    EmrOrderTdkClaimStatus.NotFound,
                    "Parameter klaim order tindakan tidak lengkap.");
            }

            var payload = new
            {
                chartId = chartId.Trim(),
                chartOrderId = chartOrderId.Trim(),
                items = items.Select(i => new
                {
                    chartOrderItemId = i.ChartOrderItemId.Trim(),
                    tarifId = i.TarifId.Trim(),
                    impleId = i.ImpleId.Trim()
                }).ToList()
            };

            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);
            var restRequest = new RestRequest("api/Chart/OrderTindakan/Claim", Method.Post)
                .AddStringBody(JsonSerializer.Serialize(payload, JsonOptions), DataFormat.Json);
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecutePostAsync(restRequest, cancellationToken);
            if (response.IsSuccessful)
            {
                var claimedItems = ParseClaimedItems(response.Content);
                return new EmrOrderTdkClaimResult(
                    EmrOrderTdkClaimStatus.Success,
                    null,
                    claimedItems);
            }

            if (response.StatusCode == HttpStatusCode.Conflict)
                return new EmrOrderTdkClaimResult(
                    EmrOrderTdkClaimStatus.Conflict,
                    DescribeHttpFailure(response));

            if (response.StatusCode is HttpStatusCode.NotFound
                or HttpStatusCode.UnprocessableEntity
                or HttpStatusCode.BadRequest)
            {
                return new EmrOrderTdkClaimResult(
                    EmrOrderTdkClaimStatus.NotFound,
                    DescribeHttpFailure(response));
            }

            return new EmrOrderTdkClaimResult(
                EmrOrderTdkClaimStatus.NetworkOrTimeoutError,
                DescribeHttpFailure(response));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new EmrOrderTdkClaimResult(
                EmrOrderTdkClaimStatus.NetworkOrTimeoutError,
                $"EMR order tindakan gateway gagal: {ex.Message}");
        }
    }

    public async Task<EmrOrderTdkDeleteResult> DeleteImplementationAsync(
        string impleId,
        string? chartOrderItemId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new EmrOrderTdkDeleteResult(false, "Konfigurasi Emr:BaseApiUrl belum diisi.");

            if (string.IsNullOrWhiteSpace(impleId))
                return new EmrOrderTdkDeleteResult(false, "ImpleId kosong.");

            var endpoint = $"api/Chart/OrderTindakan/Implementation/{Uri.EscapeDataString(impleId.Trim())}";
            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);
            var restRequest = new RestRequest(endpoint, Method.Delete);
            if (!string.IsNullOrWhiteSpace(chartOrderItemId))
                restRequest.AddQueryParameter("chartOrderItemId", chartOrderItemId.Trim());
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecuteAsync(restRequest, cancellationToken);
            if (response.StatusCode is HttpStatusCode.OK
                or HttpStatusCode.NoContent
                or HttpStatusCode.NotFound)
            {
                return new EmrOrderTdkDeleteResult(true, null);
            }

            return new EmrOrderTdkDeleteResult(false, DescribeHttpFailure(response));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new EmrOrderTdkDeleteResult(false, $"EMR order tindakan gateway gagal: {ex.Message}");
        }
    }

    private async Task<EmrOrderTdkQueryResult> ExecuteQueryAsync(
        string endpoint,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
                return new EmrOrderTdkQueryResult(false, [], "Konfigurasi Emr:BaseApiUrl belum diisi.");

            var baseUrl = $"{_options.BaseApiUrl.Trim().TrimEnd('/')}/";
            var client = _restClientFactory.Create(baseUrl);
            var restRequest = new RestRequest(endpoint, Method.Get);
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecuteGetAsync(restRequest, cancellationToken);
            if (!response.IsSuccessful)
                return new EmrOrderTdkQueryResult(false, [], DescribeHttpFailure(response));

            var orders = ParseOrderList(response.Content);
            return new EmrOrderTdkQueryResult(true, orders, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new EmrOrderTdkQueryResult(false, [], $"EMR order tindakan gateway gagal: {ex.Message}");
        }
    }

    private static IReadOnlyList<EmrOrderTdkDto> ParseOrderList(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(content);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                return JsonSerializer.Deserialize<List<EmrOrderTdkDto>>(content, JsonOptions) ?? [];
            }

            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && TryGetPropertyIgnoreCase(doc.RootElement, "data", out var dataElement)
                && dataElement.ValueKind == JsonValueKind.Array)
            {
                return dataElement.Deserialize<List<EmrOrderTdkDto>>(JsonOptions) ?? [];
            }

            return [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static IReadOnlyList<EmrOrderTdkClaimedItemDto> ParseClaimedItems(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return [];

        try
        {
            using var doc = JsonDocument.Parse(content);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return [];

            var targetObj = doc.RootElement;
            if (TryGetPropertyIgnoreCase(doc.RootElement, "data", out var dataElement)
                && dataElement.ValueKind == JsonValueKind.Object)
            {
                targetObj = dataElement;
            }

            if (TryGetPropertyIgnoreCase(targetObj, "claimedItems", out var itemsElement)
                && itemsElement.ValueKind == JsonValueKind.Array)
            {
                return itemsElement.Deserialize<List<EmrOrderTdkClaimedItemDto>>(JsonOptions) ?? [];
            }

            return [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool TryGetPropertyIgnoreCase(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        foreach (var prop in element.EnumerateObject())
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
        var detail = string.IsNullOrWhiteSpace(response.ErrorMessage)
            ? response.StatusDescription
            : response.ErrorMessage;
        var bodySnippet = ExtractErrorMessage(response.Content);
        var suffix = string.IsNullOrWhiteSpace(bodySnippet) ? detail : bodySnippet;
        return $"EMR order tindakan gagal: HTTP {(int)response.StatusCode} {suffix}".Trim();
    }

    private static string? ExtractErrorMessage(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(content);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (TryGetPropertyIgnoreCase(doc.RootElement, "data", out var dataEl)
                && dataEl.ValueKind == JsonValueKind.String)
                return dataEl.GetString();

            if (TryGetPropertyIgnoreCase(doc.RootElement, "message", out var msgEl)
                && msgEl.ValueKind == JsonValueKind.String)
                return msgEl.GetString();

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
