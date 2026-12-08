using System.Text.Json;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestSharp;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public class EmrPreOpSignOffTaskService : IEmrPreOpSignOffTaskService
{
    private const string SignOffTaskRoute = "/api/PreOpClearance/SignOffTask";
    private const int DefaultTimeoutSeconds = 5;

    private readonly EmrOptions _opt;
    private readonly IRestClientFactory _restClientFactory;
    private readonly ILogger<EmrPreOpSignOffTaskService> _logger;

    public EmrPreOpSignOffTaskService(
        IOptions<EmrOptions> opt,
        IRestClientFactory restClientFactory,
        ILogger<EmrPreOpSignOffTaskService> logger)
    {
        _opt = opt?.Value ?? new EmrOptions();
        _restClientFactory = restClientFactory;
        _logger = logger;
    }

    public void Execute(EmrPreOpSignOffTaskCmd req)
    {
        ExecuteAsync(req).ConfigureAwait(false).GetAwaiter().GetResult();
    }

    private async Task ExecuteAsync(EmrPreOpSignOffTaskCmd req)
    {
        if (req is null)
        {
            _logger.LogWarning("Payload EmrPreOpSignOffTaskCmd kosong; pengiriman ke EMR dilewati.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_opt.BaseApiUrl))
        {
            _logger.LogInformation(
                "Konfigurasi Emr:BaseApiUrl kosong; push tugas sign-off EMR untuk ClearanceId {ClearanceId} dilewati (EMR dapat menarik via pull endpoint).",
                req.ClearanceId);
            return;
        }

        try
        {
            var client = _restClientFactory.Create(_opt.BaseApiUrl);
            var restRequest = new RestRequest(SignOffTaskRoute, Method.Post)
                .AddStringBody(JsonSerializer.Serialize(req), DataFormat.Json);
            restRequest.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds);

            var response = await client.ExecutePostAsync(restRequest).ConfigureAwait(false);
            if (!response.IsSuccessful)
            {
                var detail = string.IsNullOrWhiteSpace(response.ErrorMessage)
                    ? response.StatusDescription
                    : response.ErrorMessage;
                _logger.LogWarning(
                    "Push tugas sign-off EMR gagal untuk ClearanceId {ClearanceId}: HTTP {StatusCode} {Detail}",
                    req.ClearanceId,
                    (int)response.StatusCode,
                    detail);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Terjadi exception saat push tugas sign-off EMR untuk ClearanceId {ClearanceId}.",
                req.ClearanceId);
        }
    }
}
