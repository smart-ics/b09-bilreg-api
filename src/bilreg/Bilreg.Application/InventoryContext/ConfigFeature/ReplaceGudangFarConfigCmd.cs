using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.InventoryContext.ConfigFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.InventoryContext.ConfigFeature;

public record ReplaceGudangFarConfigCmd(
    string ConfigKey,
    IReadOnlyList<string> Values,
    string UserId) : IRequest<GudangFarConfigResponse>;

public class ReplaceGudangFarConfigHandler : IRequestHandler<ReplaceGudangFarConfigCmd, GudangFarConfigResponse>
{
    private readonly IGudangFarConfigRepo _repo;
    private readonly ILayananRepo _layananRepo;
    private readonly ITglJamProvider? _tglJamProvider;

    public ReplaceGudangFarConfigHandler(
        IGudangFarConfigRepo repo,
        ILayananRepo layananRepo,
        ITglJamProvider? tglJamProvider = null)
    {
        _repo = repo;
        _layananRepo = layananRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<GudangFarConfigResponse> Handle(ReplaceGudangFarConfigCmd request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConfigKey))
            throw new ArgumentException("ConfigKey wajib diisi.", nameof(request.ConfigKey));

        var normalizedKey = request.ConfigKey.Trim().ToUpperInvariant();
        var rawValues = request.Values ?? [];

        var normalizedValues = new List<string>(rawValues.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawValues)
        {
            var trimmed = raw?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmed))
                throw new ArgumentException("ConfigValue tidak boleh kosong.", nameof(request.Values));

            if (seen.Add(trimmed))
                normalizedValues.Add(trimmed);
        }

        if (normalizedKey == GudangFarConfigKeys.LayananGudang)
        {
            if (normalizedValues.Count == 0)
                throw new ArgumentException("Minimal satu unit layanan gudang harus dikonfigurasi.", nameof(request.Values));

            foreach (var layananId in normalizedValues)
            {
                if (layananId.Length > 5)
                    throw new ArgumentException($"LayananId '{layananId}' melebihi batas 5 karakter.", nameof(request.Values));

                var layanan = _layananRepo.LoadEntity(LayananType.Key(layananId));
                if (!layanan.HasValue)
                    throw new ArgumentException($"Layanan '{layananId}' tidak ditemukan di master ta_layanan.", nameof(request.Values));

                if (!layanan.Value.IsAktif)
                    throw new ArgumentException($"Layanan '{layananId}' tidak aktif di master ta_layanan.", nameof(request.Values));
            }
        }

        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        _repo.ReplaceByKey(normalizedKey, normalizedValues, actor, now);

        return Task.FromResult(new GudangFarConfigResponse(normalizedKey, normalizedValues));
    }
}
