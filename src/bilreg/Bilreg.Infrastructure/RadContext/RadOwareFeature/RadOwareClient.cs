using System.Text;
using System.Text.Json;
using Bilreg.Application.RadContext.RadOwareFeature;
using Bilreg.Infrastructure.LabContext.LabOwareFeature;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.RadContext.RadOwareFeature;

public class RadOwareClient : IRadOwareClient
{
    public const string HttpClientName = "OwareClient";

    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly HttpClient? _directHttpClient;
    private readonly OwareOptions _options;

    public RadOwareClient(
        IHttpClientFactory httpClientFactory,
        IOptions<OwareOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    internal RadOwareClient(
        HttpClient httpClient,
        IOptions<OwareOptions> options)
    {
        _directHttpClient = httpClient;
        _options = options.Value;
    }

    public bool IsActive => _options.IsConfiguredAndValid;

    public RadOwareSendResult SendOrder(string payloadJson)
        => SendOrderAsync(payloadJson).ConfigureAwait(false).GetAwaiter().GetResult();

    public async Task<RadOwareSendResult> SendOrderAsync(
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return new RadOwareSendResult(false, ErrorMessage: "Payload is empty.");

        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
            return new RadOwareSendResult(false, ErrorMessage: "OWARE BaseUrl is not configured.");

        var client = _directHttpClient ?? _httpClientFactory?.CreateClient(HttpClientName);
        if (client is null)
            return new RadOwareSendResult(false, ErrorMessage: "HttpClient could not be created.");

        var baseUrl = _options.BaseUrl.TrimEnd('/');
        var endpoint = string.IsNullOrWhiteSpace(_options.OrderPacsEndpoint)
            ? "/api/order/pacs"
            : (_options.OrderPacsEndpoint.StartsWith('/') ? _options.OrderPacsEndpoint : "/" + _options.OrderPacsEndpoint);
        var targetUrl = $"{baseUrl}{endpoint}";

        using var request = new HttpRequestMessage(HttpMethod.Post, targetUrl);
        request.Content = new StringContent(payloadJson, Encoding.UTF8, "application/json");

        try
        {
            var timeoutSec = _options.TimeoutSeconds > 0 ? _options.TimeoutSeconds : 10;
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var response = await client.SendAsync(request, linkedCts.Token);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(linkedCts.Token);
                var (isFailed, failMsg, accessionNo) = ParseSuccessPayload(content);
                if (isFailed)
                    return new RadOwareSendResult(false, ErrorMessage: TruncateError(failMsg ?? "OWARE returned failure"));

                return new RadOwareSendResult(true, AccessionNo: accessionNo);
            }

            var errBody = await response.Content.ReadAsStringAsync(linkedCts.Token);
            var errorMsg = $"OWARE error HTTP {(int)response.StatusCode} {response.ReasonPhrase}: {errBody}".Trim();
            return new RadOwareSendResult(false, ErrorMessage: TruncateError(errorMsg));
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return new RadOwareSendResult(false, ErrorMessage: TruncateError($"OWARE request timeout after {_options.TimeoutSeconds}s: {ex.Message}"));
        }
        catch (HttpRequestException ex)
        {
            return new RadOwareSendResult(false, ErrorMessage: TruncateError($"OWARE connection error: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return new RadOwareSendResult(false, ErrorMessage: TruncateError($"OWARE unexpected error: {ex.Message}"));
        }
    }

    private static (bool IsFailed, string? ErrorMessage, string? AccessionNo) ParseSuccessPayload(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return (false, null, null);

        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (false, null, null);

            if (TryGetPropertyIgnoreCase(root, "data", out var dataProp) && dataProp.ValueKind == JsonValueKind.Object)
            {
                if (TryGetPropertyIgnoreCase(dataProp, "success", out var dataSuccessProp)
                    && dataSuccessProp.ValueKind == JsonValueKind.False)
                {
                    var msg = TryGetStringIgnoreCase(dataProp, "message") ?? "OWARE returned failure";
                    return (true, msg, null);
                }

                var accessionNo = ExtractAccessionNo(dataProp);
                return (false, null, accessionNo);
            }

            if (TryGetPropertyIgnoreCase(root, "success", out var rootSuccessProp)
                && rootSuccessProp.ValueKind == JsonValueKind.False)
            {
                var msg = TryGetStringIgnoreCase(root, "message") ?? "OWARE returned failure";
                return (true, msg, null);
            }

            return (false, null, ExtractAccessionNo(root));
        }
        catch
        {
            return (false, null, null);
        }
    }

    private static string? ExtractAccessionNo(JsonElement element)
    {
        var direct = TryGetStringIgnoreCase(element, "accessionNo")
            ?? TryGetStringIgnoreCase(element, "accessionNumber");
        if (!string.IsNullOrWhiteSpace(direct))
            return direct;

        if (TryGetPropertyIgnoreCase(element, "listTarif", out var listTarif)
            && listTarif.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in listTarif.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                var itemAcc = TryGetStringIgnoreCase(item, "accessionNumber")
                    ?? TryGetStringIgnoreCase(item, "accessionNo");
                if (!string.IsNullOrWhiteSpace(itemAcc))
                    return itemAcc;
            }
        }

        return null;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        foreach (var prop in element.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string? TryGetStringIgnoreCase(JsonElement element, string name)
    {
        if (TryGetPropertyIgnoreCase(element, name, out var prop) && prop.ValueKind == JsonValueKind.String)
            return prop.GetString();
        return null;
    }

    private static string TruncateError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return "OWARE PACS send failed";
        return error.Length > 200 ? error[..200] : error;
    }
}
