using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.ConfigFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.ConfigFeature;

public record ReplaceAptConfigLocalCmd(
    string ConfigKey,
    string WorkstationId,
    IReadOnlyList<string> Values,
    string UserId) : IRequest<AptConfigLocalResponse>;

public class ReplaceAptConfigLocalHandler : IRequestHandler<ReplaceAptConfigLocalCmd, AptConfigLocalResponse>
{
    private readonly IAptConfigLocalRepo _repo;
    private readonly ILayananRepo _layananRepo;

    public ReplaceAptConfigLocalHandler(IAptConfigLocalRepo repo, ILayananRepo layananRepo)
    {
        _repo = repo;
        _layananRepo = layananRepo;
    }

    public Task<AptConfigLocalResponse> Handle(ReplaceAptConfigLocalCmd request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ConfigKey))
            throw new ArgumentException("ConfigKey wajib diisi.", nameof(request.ConfigKey));
        if (string.IsNullOrWhiteSpace(request.WorkstationId))
            throw new ArgumentException("WorkstationId wajib diisi.", nameof(request.WorkstationId));

        var normalizedKey = request.ConfigKey.Trim().ToUpperInvariant();
        var normalizedWorkstationId = request.WorkstationId.Trim();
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

        if (normalizedKey == AptConfigKeys.DefaultLayananId)
        {
            if (normalizedValues.Count > 1)
                throw new ArgumentException("DEFAULT_LAYANAN_ID hanya boleh memiliki maksimal 1 nilai.", nameof(request.Values));

            foreach (var layananId in normalizedValues)
            {
                if (layananId.Length > 5)
                    throw new ArgumentException($"LayananId '{layananId}' melebihi batas 5 karakter.", nameof(request.Values));

                var layanan = _layananRepo.LoadEntity(LayananType.Key(layananId));
                if (!layanan.HasValue)
                    throw new KeyNotFoundException($"Layanan '{layananId}' tidak ditemukan di master ta_layanan.");
            }
        }

        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        _repo.ReplaceByKeyWorkstation(normalizedKey, normalizedWorkstationId, normalizedValues, actor, DateTime.Now);

        return Task.FromResult(new AptConfigLocalResponse(normalizedKey, normalizedWorkstationId, normalizedValues));
    }
}
