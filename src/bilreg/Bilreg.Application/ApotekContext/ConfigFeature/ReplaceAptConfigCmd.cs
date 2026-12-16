using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record ReplaceAptConfigCmd(
    string ConfigKey,
    IReadOnlyList<string> Values,
    string UserId) : IRequest<AptConfigResponse>;

public class ReplaceAptConfigHandler : IRequestHandler<ReplaceAptConfigCmd, AptConfigResponse>
{
    private readonly IAptConfigRepo _repo;
    private readonly ILayananRepo _layananRepo;

    public ReplaceAptConfigHandler(IAptConfigRepo repo, ILayananRepo layananRepo)
    {
        _repo = repo;
        _layananRepo = layananRepo;
    }

    public Task<AptConfigResponse> Handle(ReplaceAptConfigCmd request, CancellationToken cancellationToken)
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

        if (normalizedKey == AptConfigKeys.LayananApotek)
        {
            foreach (var layananId in normalizedValues)
            {
                if (layananId.Length > 5)
                    throw new ArgumentException($"LayananId '{layananId}' melebihi batas 5 karakter.", nameof(request.Values));

                var layanan = _layananRepo.LoadEntity(LayananType.Key(layananId));
                if (!layanan.HasValue)
                    throw new ArgumentException($"Layanan '{layananId}' tidak ditemukan di master ta_layanan.", nameof(request.Values));
            }
        }

        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        _repo.ReplaceByKey(normalizedKey, normalizedValues, actor, DateTime.Now);

        return Task.FromResult(new AptConfigResponse(normalizedKey, normalizedValues));
    }
}
