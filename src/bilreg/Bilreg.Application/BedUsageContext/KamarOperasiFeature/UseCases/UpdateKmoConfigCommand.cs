using System.Globalization;
using System.Text.Json;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

/// <summary>Command to update a KMO screen-owned configuration key with validation and audit logging.</summary>
public sealed record UpdateKmoConfigCommand(
    string ConfigKey,
    string ConfigValue,
    KmoCommandContext Context) : IRequest<KmoConfigResponse>;

public sealed class UpdateKmoConfigHandler : IRequestHandler<UpdateKmoConfigCommand, KmoConfigResponse>
{
    private const string AuditOrderOpId = "KMO_CONFIG";
    private const string AuditAction = "KMO_CONFIG_UPDATED";

    private readonly IKmoConfigRepo _configRepo;
    private readonly IKmoConfigResolver _resolver;
    private readonly ILayananRepo _layananRepo;
    private readonly ITglJamProvider? _tglJamProvider;

    public UpdateKmoConfigHandler(
        IKmoConfigRepo configRepo,
        IKmoConfigResolver resolver,
        ILayananRepo layananRepo,
        ITglJamProvider? tglJamProvider = null)
    {
        _configRepo = configRepo;
        _resolver = resolver;
        _layananRepo = layananRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<KmoConfigResponse> Handle(UpdateKmoConfigCommand request, CancellationToken cancellationToken)
    {
        ValidateContext(request.Context);

        var normalizedKey = KmoConfigKeys.Normalize(request.ConfigKey);
        if (!KmoConfigKeys.IsValid(normalizedKey))
        {
            throw new KmoBusinessException(
                KmoErrorCodes.ConfigKeyInvalid,
                $"Configuration key '{request.ConfigKey}' tidak valid untuk KMO.",
                422,
                new { configKey = request.ConfigKey });
        }

        var normalizedValue = ValidateAndNormalizeValue(normalizedKey, request.ConfigValue);
        var existingValue = _configRepo.GetByKey(normalizedKey)?.ConfigValue ?? string.Empty;
        var now = _tglJamProvider?.Now ?? DateTime.Now;
        var actorId = request.Context.ActorId.Trim();

        _configRepo.Upsert(normalizedKey, normalizedValue, actorId, now);

        var payload = JsonSerializer.Serialize(new
        {
            configKey = normalizedKey,
            previousValue = existingValue,
            newValue = normalizedValue,
            source = request.Context.Audit.Source,
            correlationId = request.Context.Audit.CorrelationId
        });

        _configRepo.SaveAudit(new KmoConfigAuditRecord(
            AuditId: Ulid.NewUlid().ToString(),
            OrderOpId: AuditOrderOpId,
            Action: AuditAction,
            ActorId: actorId,
            OccurredAt: now,
            Reason: request.Context.Audit.Reason ?? string.Empty,
            IdempotencyKey: request.Context.IdempotencyKey?.Trim() ?? string.Empty,
            AggregateVersion: request.Context.AggregateVersion,
            PostingReference: normalizedKey,
            Payload: payload));

        return Task.FromResult(_resolver.ResolveAll());
    }

    private string ValidateAndNormalizeValue(string normalizedKey, string? rawValue)
    {
        var value = (rawValue ?? string.Empty).Trim();

        if (normalizedKey == KmoConfigKeys.PendingMaterialSlaHours)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours) || hours <= 0)
            {
                throw new KmoBusinessException(
                    KmoErrorCodes.ConfigValueInvalid,
                    "SLA pending material harus berupa bilangan bulat positif (jam).",
                    422,
                    new { configKey = normalizedKey, configValue = rawValue });
            }

            return hours.ToString(CultureInfo.InvariantCulture);
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new KmoBusinessException(
                KmoErrorCodes.ConfigValueInvalid,
                $"Layanan untuk '{normalizedKey}' wajib dipilih.",
                422,
                new { configKey = normalizedKey });
        }

        var layananMayBe = _layananRepo.LoadEntity(LayananType.Key(value));
        if (!layananMayBe.HasValue)
        {
            throw new KmoBusinessException(
                KmoErrorCodes.ConfigServiceInactive,
                $"Layanan '{value}' tidak ditemukan.",
                422,
                new { configKey = normalizedKey, layananId = value });
        }

        var layanan = layananMayBe.Value;
        if (!layanan.IsAktif)
        {
            throw new KmoBusinessException(
                KmoErrorCodes.ConfigServiceInactive,
                $"Layanan '{value}' tidak aktif.",
                422,
                new { configKey = normalizedKey, layananId = value });
        }

        return layanan.LayananId;
    }

    private static void ValidateContext(KmoCommandContext? context)
    {
        if (context is null ||
            string.IsNullOrWhiteSpace(context.ActorId) ||
            context.AggregateVersion < 0 ||
            context.Audit is null ||
            string.IsNullOrWhiteSpace(context.Audit.Source))
        {
            throw new KmoBusinessException(
                KmoErrorCodes.ConfigAuditInvalid,
                "Konteks actor, aggregate version (>= 0), dan audit source wajib diisi untuk perubahan konfigurasi KMO.",
                422);
        }
    }
}
