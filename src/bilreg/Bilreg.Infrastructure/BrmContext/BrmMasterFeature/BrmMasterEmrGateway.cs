using System.Net;
using System.Text.Json;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.BrmContext.BrmMasterFeature;

/// <summary>
/// RestSharp adapter gateway untuk komunikasi antara Bilreg API dan EMR25 API
/// untuk data master kodifikasi ICD-10, ICD-9-CM, dan referensi DK morbiditas.
/// </summary>
public class BrmMasterEmrGateway : IBrmMasterEmrGateway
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

    public BrmMasterEmrGateway(
        IOptions<EmrOptions> options,
        IRestClientFactory restClientFactory)
    {
        _options = options?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory;
    }

    public Task<BrmGatewayResult<IEnumerable<BrmIcd10Dto>>> SearchIcd10(string keyword, CancellationToken ct = default)
        => ExecutePostAsync<BrmSearchKeywordRequest, IEnumerable<BrmIcd10Dto>>(
            "/api/IcdX/search",
            new BrmSearchKeywordRequest(keyword ?? string.Empty),
            ct);

    public Task<BrmGatewayResult<BrmIcd10Dto>> GetIcd10(string id, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Task.FromResult(BrmGatewayResult<BrmIcd10Dto>.Fail(400, "Parameter id ICD-10 wajib diisi."));

        return ExecuteGetAsync<BrmIcd10Dto>($"/api/IcdX/{Uri.EscapeDataString(id)}", ct);
    }

    public Task<BrmGatewayResult<IEnumerable<BrmIcd9CmDto>>> SearchIcd9Cm(string keyword, CancellationToken ct = default)
        => ExecutePostAsync<BrmSearchKeywordRequest, IEnumerable<BrmIcd9CmDto>>(
            "/api/Icd9Cm/search",
            new BrmSearchKeywordRequest(keyword ?? string.Empty),
            ct);

    public Task<BrmGatewayResult<BrmIcd9CmDto>> GetIcd9Cm(string id, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Task.FromResult(BrmGatewayResult<BrmIcd9CmDto>.Fail(400, "Parameter id ICD-9-CM wajib diisi."));

        return ExecuteGetAsync<BrmIcd9CmDto>($"/api/Icd9Cm/{Uri.EscapeDataString(id)}", ct);
    }

    public Task<BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>> ListKeadaanKeluarDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmKeadaanKeluarDkDto>>("/api/Morbiditas/KeadaanKeluarDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmCaraKeluarDkDto>>> ListCaraKeluarDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmCaraKeluarDkDto>>("/api/Morbiditas/CaraKeluarDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmTempatLahirDkDto>>> ListTempatLahirDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmTempatLahirDkDto>>("/api/Morbiditas/TempatLahirDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSebabMatiDto>>> ListSebabMati(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmSebabMatiDto>>("/api/Morbiditas/SebabMati", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmAlasanPulangPaksaDto>>> ListAlasanPulangPaksa(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmAlasanPulangPaksaDto>>("/api/Morbiditas/AlasanPulangPaksa", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmCaraLahirDkDto>>> ListCaraLahirDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmCaraLahirDkDto>>("/api/Morbiditas/CaraLahirDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmPembantuPersalinanDkDto>>> ListPembantuPersalinanDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmPembantuPersalinanDkDto>>("/api/Morbiditas/PembantuPersalinanDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSebabAbortusDkDto>>> ListSebabAbortusDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmSebabAbortusDkDto>>("/api/Morbiditas/SebabAbortusDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmKeadaanLahirDkDto>>> ListKeadaanLahirDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmKeadaanLahirDkDto>>("/api/Morbiditas/KeadaanLahirDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmJenisLahirKembarDkDto>>> ListJenisLahirKembarDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmJenisLahirKembarDkDto>>("/api/Morbiditas/JenisLahirKembarDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmPeriodeBayiMatiDkDto>>> ListPeriodeBayiMatiDk(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmPeriodeBayiMatiDkDto>>("/api/Morbiditas/PeriodeBayiMatiDk", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmInfectiousDto>>> ListInfectious(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmInfectiousDto>>("/api/Infectious/List", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>> ListIcdDetailSite(string icdId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(icdId))
            return Task.FromResult(BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>.Fail(400, "Parameter icdId wajib diisi."));

        return ExecuteGetAsync<IEnumerable<BrmIcdDetailSiteDto>>($"/api/Morbiditas/IcdDetailSite/{Uri.EscapeDataString(icdId)}", ct);
    }

    public Task<BrmGatewayResult<IEnumerable<BrmIcdDetailNeoplasmaDto>>> ListIcdDetailNeoplasma(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmIcdDetailNeoplasmaDto>>("/api/Morbiditas/IcdDetailNeoplasma", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmJenisLayananNonInapDto>>> ListJenisLayananNonInap(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmJenisLayananNonInapDto>>("/api/JenisLayananNonInap/List", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmLayananDkRanapDto>>> ListLayananDkRanap(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmLayananDkRanapDto>>("/api/LayananDk/ListRanap", ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSnomedBodySiteDto>>> SearchSnomedBodySite(string keyword, CancellationToken ct = default)
        => ExecutePostAsync<BrmSearchKeywordRequest, IEnumerable<BrmSnomedBodySiteDto>>(
            "/api/SnomedCt/BodySite/search",
            new BrmSearchKeywordRequest(keyword ?? string.Empty),
            ct);

    public Task<BrmGatewayResult<IEnumerable<BrmSnomedProcedureCategoryDto>>> SearchSnomedProcedureCategory(string keyword, CancellationToken ct = default)
        => ExecutePostAsync<BrmSearchKeywordRequest, IEnumerable<BrmSnomedProcedureCategoryDto>>(
            "/api/SnomedCt/ProcedureCategory/search",
            new BrmSearchKeywordRequest(keyword ?? string.Empty),
            ct);

    public Task<BrmGatewayResult<IEnumerable<BrmEocTypeDto>>> ListEocType(CancellationToken ct = default)
        => ExecuteGetAsync<IEnumerable<BrmEocTypeDto>>("/api/CareEpisode/EocType", ct);

    private Task<BrmGatewayResult<T>> ExecuteGetAsync<T>(string route, CancellationToken ct)
    {
        var request = new RestRequest(route, Method.Get)
        {
            Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
        };
        return ExecuteAsync<T>(request, ct);
    }

    private Task<BrmGatewayResult<TResponse>> ExecutePostAsync<TRequest, TResponse>(
        string route,
        TRequest payload,
        CancellationToken ct)
    {
        var request = new RestRequest(route, Method.Post)
            .AddStringBody(JsonSerializer.Serialize(payload, JsonWriteOptions), DataFormat.Json);
        request.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);
        return ExecuteAsync<TResponse>(request, ct);
    }

    private async Task<BrmGatewayResult<T>> ExecuteAsync<T>(RestRequest restRequest, CancellationToken ct)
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
                return BrmGatewayResult<T>.Fail((int)HttpStatusCode.BadGateway, "Respons kosong dari EMR25 API.");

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
