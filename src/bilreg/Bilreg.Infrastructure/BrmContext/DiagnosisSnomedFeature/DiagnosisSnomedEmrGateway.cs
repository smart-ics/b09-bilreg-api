using System.Net;
using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.DiagnosisSnomedFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.BrmContext.DiagnosisSnomedFeature;

/// <summary>
/// RestSharp adapter gateway untuk komunikasi antara Bilreg API dan EMR25 API
/// untuk pengelolaan SNOMED CT Procedure.
/// </summary>
public class DiagnosisSnomedEmrGateway : IDiagnosisSnomedEmrGateway
{
    private const int DefaultTimeoutSeconds = 15;
    private const string UpstreamUnavailableMessage = "Layanan EMR25 API tidak dapat dihubungi atau mengalami timeout.";

    private static readonly JsonSerializerOptions JsonReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly EmrOptions _options;
    private readonly IRestClientFactory _restClientFactory;

    public DiagnosisSnomedEmrGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory;
    }

    public Task<BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>> ListByRegId(
        string regId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return Task.FromResult(BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>.Fail(400, "Parameter regId wajib diisi."));

        var request = new RestRequest($"/api/DiagnosisSnomedCt/Procedure/RegId/{Uri.EscapeDataString(regId)}", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        return ExecuteAsync<IEnumerable<BrmSnomedProcedureItemDto>>(request, allowEmptySuccess: false, ct);
    }

    public Task<BrmGatewayResult<JsonElement?>> Add(
        AddSnomedProcedureRequest request,
        CancellationToken ct = default)
        => ExecuteJsonAsync<AddSnomedProcedureRequest, JsonElement?>(
            "/api/DiagnosisSnomedCt/Procedure",
            Method.Post,
            request,
            allowEmptySuccess: true,
            ct);

    public Task<BrmGatewayResult<string>> Remove(
        RemoveSnomedProcedureRequest request,
        CancellationToken ct = default)
        => ExecuteJsonAsync<RemoveSnomedProcedureRequest, string>(
            "/api/DiagnosisSnomedCt/Procedure/Remove",
            Method.Put,
            request,
            allowEmptySuccess: true,
            ct);

    public Task<BrmGatewayResult<string>> SetUrut(
        SnomedProcedureSetUrutRequest request,
        CancellationToken ct = default)
        => ExecuteJsonAsync<SnomedProcedureSetUrutRequest, string>(
            "/api/DiagnosisSnomedCt/Procedure/SetUrut",
            Method.Put,
            request,
            allowEmptySuccess: true,
            ct);

    private Task<BrmGatewayResult<TResponse>> ExecuteJsonAsync<TRequest, TResponse>(
        string route,
        Method method,
        TRequest payload,
        bool allowEmptySuccess,
        CancellationToken ct)
    {
        var request = new RestRequest(route, method)
            .AddStringBody(JsonSerializer.Serialize(payload, JsonWriteOptions), DataFormat.Json);
        request.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);
        return ExecuteAsync<TResponse>(request, allowEmptySuccess, ct);
    }

    private async Task<BrmGatewayResult<T>> ExecuteAsync<T>(
        RestRequest restRequest,
        bool allowEmptySuccess,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseApiUrl))
            return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, "Konfigurasi Emr:BaseApiUrl belum diisi.");

        try
        {
            var client = _restClientFactory.Create(_options.BaseApiUrl);
            var response = await client.ExecuteAsync(restRequest, ct);

            if (IsTransportOrTimeoutFailure(response))
                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, UpstreamUnavailableMessage);

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var msg = ExtractErrorMessage(response.Content);
                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadRequest,
                    string.IsNullOrWhiteSpace(msg) ? "Permintaan tidak valid." : msg);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                var msg = ExtractErrorMessage(response.Content);
                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.NotFound,
                    string.IsNullOrWhiteSpace(msg) ? "Data tidak ditemukan di EMR25 API." : msg);
            }

            if (!response.IsSuccessful)
            {
                var statusCode = (int)response.StatusCode;
                if (statusCode is >= 400 and < 500)
                {
                    var msg = ExtractErrorMessage(response.Content);
                    return BrmGatewayResult<T>.Fail(statusCode,
                        string.IsNullOrWhiteSpace(msg) ? $"Permintaan ditolak EMR25 API (HTTP {statusCode})." : msg);
                }

                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, UpstreamUnavailableMessage);
            }

            if (string.IsNullOrWhiteSpace(response.Content))
            {
                if (allowEmptySuccess && typeof(T) == typeof(string))
                    return BrmGatewayResult<T>.Ok((T)(object)"Done");

                if (allowEmptySuccess && typeof(T) == typeof(JsonElement?))
                {
                    using var doneDoc = JsonDocument.Parse("\"Done\"");
                    return BrmGatewayResult<T>.Ok((T)(object)doneDoc.RootElement.Clone());
                }

                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, "Respons kosong dari EMR25 API.");
            }

            var data = DeserializeJSendOrRaw<T>(response.Content);
            if (data is null)
                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, "Gagal membaca payload respons dari EMR25 API.");

            return BrmGatewayResult<T>.Ok(data);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, UpstreamUnavailableMessage);
        }
    }

    private static bool IsTransportOrTimeoutFailure(RestResponse response)
        => response.ResponseStatus is ResponseStatus.TimedOut or ResponseStatus.Error or ResponseStatus.Aborted
           && (int)response.StatusCode == 0;

    private static T? DeserializeJSendOrRaw<T>(string content)
    {
        using var doc = JsonDocument.Parse(content);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in root.EnumerateObject())
            {
                if (string.Equals(prop.Name, "data", StringComparison.OrdinalIgnoreCase))
                    return prop.Value.Deserialize<T>(JsonReadOptions);
            }
        }

        return JsonSerializer.Deserialize<T>(content, JsonReadOptions);
    }

    private static string ExtractErrorMessage(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return string.Empty;

        var trimmed = content.Trim();
        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.String)
                return root.GetString() ?? string.Empty;

            if (root.ValueKind == JsonValueKind.Object)
            {
                string[] candidateKeys = ["data", "message", "detail", "error", "title"];
                foreach (var key in candidateKeys)
                {
                    foreach (var prop in root.EnumerateObject())
                    {
                        if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase) &&
                            prop.Value.ValueKind == JsonValueKind.String)
                        {
                            var val = prop.Value.GetString();
                            if (!string.IsNullOrWhiteSpace(val))
                                return val.Trim();
                        }
                    }
                }
            }
        }
        catch
        {
            // Fallback ke plain text jika content bukan JSON valid
        }

        return trimmed;
    }
}
