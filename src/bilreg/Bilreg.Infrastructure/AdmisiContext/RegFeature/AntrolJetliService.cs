using System.Net;
using System.Text.Json;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.AdmisiContext.RegFeature;

public sealed class AntrolJetliService : IAntrolJetliService
{
    private const int DefaultTimeoutSeconds = 10;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly JetliOptions _opt;
    private readonly IRestClientFactory _restClientFactory;
    private readonly ILogger<AntrolJetliService> _logger;

    public AntrolJetliService(
        IOptions<JetliOptions> opt,
        IRestClientFactory restClientFactory,
        ILogger<AntrolJetliService> logger)
    {
        _opt = opt.Value;
        _restClientFactory = restClientFactory;
        _logger = logger;
    }

    public async Task<AntrolStatusResponse?> GetStatusAsync(string generateId, CancellationToken ct = default)
    {
        const string endpoint = "/api/Antrol/Status/{generateId}";
        if (string.IsNullOrWhiteSpace(generateId))
        {
            _logger.LogWarning("Antrol {Endpoint} dilewati karena generateId kosong.", endpoint);
            return null;
        }

        if (!TryEnsureBaseUrl(endpoint, generateId))
            return null;

        var resource = $"/api/Antrol/Status/{Uri.EscapeDataString(generateId.Trim())}";
        var request = new RestRequest(resource, Method.Get);

        var response = await ExecuteWithTimeoutAsync(request, endpoint, generateId, ct);
        if (response is null)
            return null;

        if (!IsHttpSuccess(response, endpoint, generateId))
            return null;

        try
        {
            var jsend = JsonSerializer.Deserialize<JSend<AntrolStatusResponse>>(response.Content ?? string.Empty, JsonOptions);
            if (jsend?.Data is null || !string.Equals(jsend.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Antrol {Endpoint} mengembalikan respons JSend tidak valid untuk GenerateId {GenerateId}. Status: {Status}, Body: {Body}",
                    endpoint, generateId, jsend?.Status, response.Content);
                return null;
            }

            return jsend.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Gagal parsing respons JSend Antrol {Endpoint} untuk GenerateId {GenerateId}. Body: {Body}",
                endpoint, generateId, response.Content);
            return null;
        }
    }

    public Task<bool> AddAsync(AntrolAddRequest request, CancellationToken ct = default)
        => PostAsync("/api/Antrol/Add", request.GenerateId, request, ct);

    public Task<bool> SendTaskAsync(AntrolTaskRequest request, CancellationToken ct = default)
        => PostAsync("/api/Antrol/Task", request.GenerateId, request, ct);

    public Task<bool> BatalPasienAsync(AntrolBatalPasienRequest request, CancellationToken ct = default)
        => PostAsync("/api/Antrol/BatalPasien", request.GenerateId, request, ct);

    private async Task<bool> PostAsync<TRequest>(
        string endpoint,
        string generateId,
        TRequest payload,
        CancellationToken ct)
    {
        if (!TryEnsureBaseUrl(endpoint, generateId))
            return false;

        var request = new RestRequest(endpoint, Method.Post);
        var jsonBody = JsonSerializer.Serialize(payload, JsonOptions);
        request.AddStringBody(jsonBody, ContentType.Json);

        var response = await ExecuteWithTimeoutAsync(request, endpoint, generateId, ct);
        if (response is null)
            return false;

        if (!IsHttpSuccess(response, endpoint, generateId))
            return false;

        try
        {
            var jsend = JsonSerializer.Deserialize<JSend<JsonElement>>(response.Content ?? string.Empty, JsonOptions);
            if (jsend is null || !string.Equals(jsend.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Antrol {Endpoint} mengembalikan status JSend non-success untuk GenerateId {GenerateId}. Status: {Status}, Body: {Body}",
                    endpoint, generateId, jsend?.Status, response.Content);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Gagal parsing respons JSend Antrol {Endpoint} untuk GenerateId {GenerateId}. Body: {Body}",
                endpoint, generateId, response.Content);
            return false;
        }
    }

    private bool TryEnsureBaseUrl(string endpoint, string generateId)
    {
        if (!string.IsNullOrWhiteSpace(_opt.BaseApiUrl))
            return true;

        _logger.LogWarning(
            "Antrol {Endpoint} dilewati untuk GenerateId {GenerateId} karena Jetli:BaseApiUrl kosong.",
            endpoint, generateId);
        return false;
    }

    private async Task<RestResponse?> ExecuteWithTimeoutAsync(
        RestRequest request,
        string endpoint,
        string generateId,
        CancellationToken ct)
    {
        var timeoutSeconds = _opt.TimeoutSeconds > 0 ? _opt.TimeoutSeconds : DefaultTimeoutSeconds;
        var timeout = TimeSpan.FromSeconds(timeoutSeconds);
        request.Timeout = timeout;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using var client = _restClientFactory.Create(_opt.BaseApiUrl.Trim());
            return await client.ExecuteAsync(request, timeoutCts.Token);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(
                ex,
                "Timeout ({TimeoutSeconds}s) saat memanggil Antrol {Endpoint} untuk GenerateId {GenerateId}.",
                timeoutSeconds, endpoint, generateId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Kesalahan transport saat memanggil Antrol {Endpoint} untuk GenerateId {GenerateId}.",
                endpoint, generateId);
            return null;
        }
    }

    private bool IsHttpSuccess(RestResponse response, string endpoint, string generateId)
    {
        if (response.StatusCode == HttpStatusCode.OK && response.IsSuccessful)
            return true;

        var errorMessage = ExtractJSendErrorMessage(response.Content) ?? response.ErrorMessage ?? response.StatusDescription;
        _logger.LogWarning(
            "Antrol {Endpoint} gagal untuk GenerateId {GenerateId}. HttpStatusCode: {HttpStatusCode}, Error: {ErrorMessage}",
            endpoint, generateId, (int)response.StatusCode, errorMessage);
        return false;
    }

    private static string? ExtractJSendErrorMessage(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            var jsend = JsonSerializer.Deserialize<JSend<JsonElement>>(content, JsonOptions);
            if (jsend is null)
                return content;

            if (jsend.Data.ValueKind == JsonValueKind.String)
                return jsend.Data.GetString();

            if (jsend.Data.ValueKind != JsonValueKind.Undefined && jsend.Data.ValueKind != JsonValueKind.Null)
                return jsend.Data.GetRawText();

            return jsend.Status;
        }
        catch
        {
            return content;
        }
    }
}
