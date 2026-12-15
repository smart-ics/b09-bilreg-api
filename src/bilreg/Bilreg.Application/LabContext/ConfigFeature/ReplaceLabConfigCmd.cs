using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.ConfigFeature;

public record ReplaceLabConfigCmd(
    string ConfigKey,
    IReadOnlyList<string> Values,
    string UserId) : IRequest<LabConfigResponse>;

public class ReplaceLabConfigHandler : IRequestHandler<ReplaceLabConfigCmd, LabConfigResponse>
{
    private const int MaxConfigValueLength = 500;
    private readonly ILabConfigRepo _repo;
    private readonly ITglJamProvider? _tglJamProvider;

    public ReplaceLabConfigHandler(
        ILabConfigRepo repo,
        ITglJamProvider? tglJamProvider = null)
    {
        _repo = repo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<LabConfigResponse> Handle(ReplaceLabConfigCmd request, CancellationToken cancellationToken)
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

            if (trimmed.Length > MaxConfigValueLength)
                throw new ArgumentException(
                    $"ConfigValue melebihi batas {MaxConfigValueLength} karakter.",
                    nameof(request.Values));

            if (seen.Add(trimmed))
                normalizedValues.Add(trimmed);
        }

        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        _repo.ReplaceByKey(normalizedKey, normalizedValues, actor, now);

        return Task.FromResult(new LabConfigResponse(normalizedKey, normalizedValues));
    }
}
