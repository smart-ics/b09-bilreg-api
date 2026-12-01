using System.Net;
using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.MorbiditasFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.BrmContext.MorbiditasFeature;

/// <summary>
/// RestSharp adapter gateway untuk komunikasi antara Bilreg API dan EMR25 API
/// untuk pengelolaan rekaman morbiditas pasien.
/// </summary>
public class MorbiditasEmrGateway : IMorbiditasEmrGateway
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

    public MorbiditasEmrGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory;
    }

    public Task<BrmGatewayResult<string>> Create(BrmMorbiditasCreateRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasCreateRequest, string>("/api/Morbiditas", Method.Post, request, allowEmptySuccess: true, ct);

    public async Task<BrmGatewayResult<BrmMorbiditasGetDto>> GetByRegId(string regId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return BrmGatewayResult<BrmMorbiditasGetDto>.Fail(400, "Parameter regId wajib diisi.");

        var request = new RestRequest($"/api/Morbiditas/{Uri.EscapeDataString(regId)}", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        var result = await ExecuteAsync<BrmMorbiditasGetDto>(request, allowEmptySuccess: false, ct);
        if (!result.Success || result.Data is null)
            return result;

        var normalizedDiagList = NormalizeDiagList(result.Data.DiagList);
        return BrmGatewayResult<BrmMorbiditasGetDto>.Ok(result.Data with { DiagList = normalizedDiagList });
    }

    private static IEnumerable<BrmMorbiditasDiagItemDto> NormalizeDiagList(IEnumerable<BrmMorbiditasDiagItemDto>? diagList)
    {
        if (diagList is null)
            return [];

        var items = diagList.ToList();
        var hasExplicitPrimary = items.Any(x => x.IsUtama);

        return items.Select((item, index) =>
        {
            var noUrut = item.NoUrut > 0 ? item.NoUrut : index + 1;
            var isUtama = hasExplicitPrimary ? item.IsUtama : noUrut == 1;
            return item with { NoUrut = noUrut, IsUtama = isUtama };
        }).ToList();
    }

    public Task<BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>> ListPasien(
        string tglYmd,
        string? layananId = null,
        string? dokterId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(tglYmd))
            return Task.FromResult(BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>.Fail(400, "Parameter tglYmd wajib diisi."));

        var request = new RestRequest("/api/Morbiditas/ListPasien", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        request.AddQueryParameter("tglYmd", tglYmd);
        if (!string.IsNullOrWhiteSpace(layananId))
            request.AddQueryParameter("layananId", layananId);
        if (!string.IsNullOrWhiteSpace(dokterId))
            request.AddQueryParameter("dokterId", dokterId);

        return ExecuteAsync<IEnumerable<BrmMorbiditasPasienListItemDto>>(request, allowEmptySuccess: false, ct);
    }

    public Task<BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>> ListByPeriode(
        string tgl1,
        string tgl2,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(tgl1) || string.IsNullOrWhiteSpace(tgl2))
            return Task.FromResult(BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>.Fail(400, "Parameter tgl1 dan tgl2 wajib diisi."));

        var request = new RestRequest($"/api/Morbiditas/{Uri.EscapeDataString(tgl1)}/{Uri.EscapeDataString(tgl2)}", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        return ExecuteAsync<IEnumerable<BrmMorbiditasListItemDto>>(request, allowEmptySuccess: false, ct);
    }

    public Task<BrmGatewayResult<string>> AddDischarge(BrmMorbiditasDischargeRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasDischargeRequest, string>("/api/Morbiditas/discharge", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddProcedure(BrmMorbiditasProcedureRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasProcedureRequest, string>("/api/Morbiditas/procedure", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddAdditionalCare(BrmMorbiditasAdditionalCareRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAdditionalCareRequest, string>("/api/Morbiditas/additionalCare", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddMaternal(BrmMorbiditasMaternalRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasMaternalRequest, string>("/api/Morbiditas/maternal", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddNeonatal(BrmMorbiditasNeonatalRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasNeonatalRequest, string>("/api/Morbiditas/neonatal", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> SetLayanan(BrmMorbiditasSetLayananRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasSetLayananRequest, string>("/api/Morbiditas/layanan", Method.Put, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagReguler(BrmMorbiditasAddDiagRegulerRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagRegulerRequest, string>("/api/Morbiditas/diagReguler", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagRegulerDetailSite(BrmMorbiditasAddDiagRegulerDetailSiteRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagRegulerDetailSiteRequest, string>("/api/Morbiditas/diagRegulerDetailSite", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagKecelakaan(BrmMorbiditasAddDiagKecelakaanRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagKecelakaanRequest, string>("/api/Morbiditas/diagKecelakaan", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagNeoplasma(BrmMorbiditasAddDiagNeoplasmaRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagNeoplasmaRequest, string>("/api/Morbiditas/diagNeoplasma", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagDagger(BrmMorbiditasAddDiagDaggerRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagDaggerRequest, string>("/api/Morbiditas/diagDagger", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagDaggerOptional(BrmMorbiditasAddDiagDaggerOptionalRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagDaggerOptionalRequest, string>("/api/Morbiditas/diagDaggerOptional", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> AddDiagKetunaan(BrmMorbiditasAddDiagKetunaanRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasAddDiagKetunaanRequest, string>("/api/Morbiditas/diagKetunaan", Method.Patch, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> DeleteDiag(BrmMorbiditasDeleteDiagRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasDeleteDiagRequest, string>("/api/Morbiditas/Diag", Method.Delete, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> SetDiagUrut(BrmMorbiditasDiagSetUrutRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasDiagSetUrutRequest, string>("/api/Morbiditas/Diag/SetUrut", Method.Put, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> Verify(BrmMorbiditasVerifyRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasVerifyRequest, string>("/api/Morbiditas/verify", Method.Put, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<string>> Unlock(BrmMorbiditasUnlockRequest request, CancellationToken ct = default)
        => ExecuteJsonAsync<BrmMorbiditasUnlockRequest, string>("/api/Morbiditas/unlock", Method.Put, request, allowEmptySuccess: true, ct);

    public Task<BrmGatewayResult<JsonElement?>> GetDoctorDiagnosis(string regId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(regId))
            return Task.FromResult(BrmGatewayResult<JsonElement?>.Fail(400, "Parameter regId wajib diisi."));

        var request = new RestRequest($"/api/Diagnosis10/{Uri.EscapeDataString(regId)}", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        return ExecuteAsync<JsonElement?>(request, allowEmptySuccess: false, ct);
    }

    public Task<BrmGatewayResult<JsonElement?>> GetChart(string chartId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(chartId))
            return Task.FromResult(BrmGatewayResult<JsonElement?>.Fail(400, "Parameter chartId wajib diisi."));

        var request = new RestRequest($"/api/Chart/{Uri.EscapeDataString(chartId)}", Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        return ExecuteAsync<JsonElement?>(request, allowEmptySuccess: false, ct);
    }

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
