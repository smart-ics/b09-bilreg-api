using System.Net;
using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.RencanaKontrolFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.BrmContext.RencanaKontrolFeature;

/// <summary>
/// RestSharp adapter gateway untuk komunikasi antara Bilreg API dan EMR25 API
/// untuk pengelolaan Rencana Kontrol / Episode of Care.
/// </summary>
public class RencanaKontrolEmrGateway : IRencanaKontrolEmrGateway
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

    public RencanaKontrolEmrGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory;
    }

    public async Task<BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>> ListByPasienId(
        string pasienId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(pasienId))
            return BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>.Fail(400, "Parameter pasienId wajib diisi.");

        var request = new RestRequest($"/api/RencanaKontrols/{Uri.EscapeDataString(pasienId)}/List", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        var result = await ExecuteAsync<IEnumerable<EmrRencanaKontrolItemDto>>(request, allowEmptySuccess: false, ct);
        if (!result.Success)
            return BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>.Fail(result.StatusCode, result.ErrorMessage ?? UpstreamUnavailableMessage);

        var mapped = (result.Data ?? []).Select(MapToBrmItem).ToList();
        return BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>.Ok(mapped);
    }

    private static BrmRencanaKontrolItemDto MapToBrmItem(EmrRencanaKontrolItemDto item) => new()
    {
        RencanaKontrolId = item.RencanaKontrolId,
        RegId = item.RegId,
        PasienId = item.PasienId,
        TglKontrol = item.TglRencanaKontrol ?? item.TglKontrol,
        LayananId = item.LayananTujuanId ?? item.LayananId,
        LayananName = item.LayananTujuanName ?? item.LayananName,
        DokterId = item.DokterTujuanId ?? item.DokterId,
        DokterName = item.DokterTujuanName ?? item.DokterName,
        EocTypeId = item.EocTypeId,
        EocTypeName = item.EocTypeName,
        Keterangan = !string.IsNullOrWhiteSpace(item.AlasanKontrol) ? item.AlasanKontrol : item.Keterangan
    };

    private sealed record EmrRencanaKontrolItemDto
    {
        public string RencanaKontrolId { get; init; } = string.Empty;
        public string? RegId { get; init; }
        public string PasienId { get; init; } = string.Empty;
        public string? TglRencanaKontrol { get; init; }
        public string? TglKontrol { get; init; }
        public string? LayananTujuanId { get; init; }
        public string? LayananTujuanName { get; init; }
        public string? LayananId { get; init; }
        public string? LayananName { get; init; }
        public string? DokterTujuanId { get; init; }
        public string? DokterTujuanName { get; init; }
        public string? DokterId { get; init; }
        public string? DokterName { get; init; }
        public string? EocTypeId { get; init; }
        public string? EocTypeName { get; init; }
        public string? AlasanKontrol { get; init; }
        public string? Keterangan { get; init; }
    }

    public Task<BrmGatewayResult<string>> PatchEocType(
        PatchRencanaKontrolEocRequest request,
        CancellationToken ct = default)
        => ExecuteJsonAsync<PatchRencanaKontrolEocRequest, string>(
            "/api/RencanaKontrols/EocType",
            Method.Patch,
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
