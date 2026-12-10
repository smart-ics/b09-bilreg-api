using Ardalis.GuardClauses;
using Bilreg.Application.BedUsageContext.BedOperationalFeature;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.BedOperationalFeature;
using Bilreg.Domain.BedUsageContext.PakaiBedFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using MediatR;

namespace Bilreg.Application.BedUsageContext.PakaiBedFeature.UseCases;

public record PakaiBedBatalPreviewQuery(string PakaiBedId) : IRequest<PakaiBedBatalPreviewDto>, IPakaiBed;

public record PakaiBedBatalPreviewDto(
    bool HasPreviousBed,
    PreviousBedPreviewDto? PreviousBed,
    bool CanCancel,
    string? BlockReason);

public record PreviousBedPreviewDto(
    string PakaiBedId,
    string BedId,
    string BedCode,
    string BangsalId,
    string BangsalName,
    string Status,
    string? OccupiedByRegId = null,
    string? OccupiedByPatientName = null);

public class PakaiBedBatalPreviewQueryHandler : IRequestHandler<PakaiBedBatalPreviewQuery, PakaiBedBatalPreviewDto>
{
    private static readonly DateTime EmptyKeluarDate = new(3000, 1, 1);

    private readonly IPakaiBedRepo _pakaiBedRepo;
    private readonly IBedRepo _bedRepo;
    private readonly IBangsalRepo _bangsalRepo;
    private readonly IBedOperationalRepo _bedOperationalRepo;

    public PakaiBedBatalPreviewQueryHandler(
        IPakaiBedRepo pakaiBedRepo,
        IBedRepo bedRepo,
        IBangsalRepo bangsalRepo,
        IBedOperationalRepo bedOperationalRepo)
    {
        _pakaiBedRepo = pakaiBedRepo;
        _bedRepo = bedRepo;
        _bangsalRepo = bangsalRepo;
        _bedOperationalRepo = bedOperationalRepo;
    }

    public Task<PakaiBedBatalPreviewDto> Handle(PakaiBedBatalPreviewQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.PakaiBedId, nameof(request.PakaiBedId));

        var current = _pakaiBedRepo.LoadEntity(PakaiBedModel.Key(request.PakaiBedId.Trim()))
            .GetValueOrThrow($"Trs. Pakai Bed {request.PakaiBedId} not found");

        var history = _pakaiBedRepo.ListData(RegModel.Key(current.Reg.RegId))?.ToList() ?? [];

        var previousBed = history
            .Where(x =>
                !string.Equals(x.PakaiBedId?.Trim(), current.PakaiBedId?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                !x.AuditTrail.IsVoided &&
                x.Periode.Keluar.Timestamp != DateTime.MinValue &&
                x.Periode.Keluar.Timestamp.Date < EmptyKeluarDate &&
                x.Periode.Keluar.Timestamp <= current.Periode.Masuk.Timestamp)
            .OrderByDescending(x => x.Periode.Keluar.Timestamp)
            .ThenByDescending(x => x.Periode.Masuk.Timestamp)
            .FirstOrDefault();

        if (previousBed is null)
        {
            return Task.FromResult(new PakaiBedBatalPreviewDto(
                HasPreviousBed: false,
                PreviousBed: null,
                CanCancel: true,
                BlockReason: null));
        }

        var prevBedId = previousBed.Bed.BedId.Trim();
        var bedCode = previousBed.Bed.BedName;
        var bangsalId = string.Empty;
        var bangsalName = string.Empty;

        var maybeBed = _bedRepo.LoadEntity(BedType.Key(prevBedId));
        if (maybeBed.HasValue)
        {
            if (!string.IsNullOrWhiteSpace(maybeBed.Value.BedName))
            {
                bedCode = maybeBed.Value.BedName;
            }

            if (!string.IsNullOrWhiteSpace(maybeBed.Value.Bangsal?.BangsalId) && maybeBed.Value.Bangsal.BangsalId != "-")
            {
                bangsalId = maybeBed.Value.Bangsal.BangsalId;
                bangsalName = maybeBed.Value.Bangsal.BangsalName;
            }
        }

        if (!string.IsNullOrWhiteSpace(bangsalId))
        {
            var maybeBangsal = _bangsalRepo.LoadEntity(BangsalType.Key(bangsalId));
            if (maybeBangsal.HasValue && !string.IsNullOrWhiteSpace(maybeBangsal.Value.BangsalName))
            {
                bangsalName = maybeBangsal.Value.BangsalName;
            }
        }
        else
        {
            bangsalId = previousBed.Layanan?.LayananId ?? string.Empty;
            bangsalName = previousBed.Layanan?.LayananName ?? string.Empty;
        }

        var (status, occupiedByRegId, occupiedByPatientName, canCancel, blockReason) =
            ResolvePreviousBedStatus(prevBedId, bedCode, bangsalName);

        return Task.FromResult(new PakaiBedBatalPreviewDto(
            HasPreviousBed: true,
            PreviousBed: new PreviousBedPreviewDto(
                PakaiBedId: previousBed.PakaiBedId,
                BedId: prevBedId,
                BedCode: bedCode,
                BangsalId: bangsalId,
                BangsalName: bangsalName,
                Status: status,
                OccupiedByRegId: occupiedByRegId,
                OccupiedByPatientName: occupiedByPatientName),
            CanCancel: canCancel,
            BlockReason: blockReason));
    }

    private (string Status, string? OccupiedByRegId, string? OccupiedByPatientName, bool CanCancel, string? BlockReason)
        ResolvePreviousBedStatus(string bedId, string bedCode, string bangsalName)
    {
        var maybeOccupant = _pakaiBedRepo.GetActiveOccupant(BedType.Key(bedId));
        if (maybeOccupant.HasValue)
        {
            var occupant = maybeOccupant.Value;
            return (
                Status: "Occupied",
                OccupiedByRegId: occupant.Reg.RegId,
                OccupiedByPatientName: occupant.Reg.PasienName,
                CanCancel: false,
                BlockReason: $"Bed {bedCode} ({bangsalName}) sedang terisi oleh pasien {occupant.Reg.PasienName} ({occupant.Reg.RegId})."
            );
        }

        var maybeBedOp = _bedOperationalRepo.LoadEntity(BedOperationalModel.Key(bedId));
        if (maybeBedOp.HasValue)
        {
            var op = maybeBedOp.Value;
            if (op.CurrentReadiness is BedReadinessStatusEnum.CleaningRequired or BedReadinessStatusEnum.CleaningInProgress ||
                op.CurrentBlockerState.RestrictionType == BedRestrictionTypeEnum.Cleaning)
            {
                return (
                    Status: "Cleaning",
                    OccupiedByRegId: null,
                    OccupiedByPatientName: null,
                    CanCancel: false,
                    BlockReason: $"Bed {bedCode} ({bangsalName}) sedang dalam status pembersihan (Cleaning)."
                );
            }

            if (op.CurrentReadiness is BedReadinessStatusEnum.Blocked or BedReadinessStatusEnum.OutOfService ||
                op.CurrentBlockerState.IsBlocked ||
                op.CurrentBlockerState.RestrictionType is BedRestrictionTypeEnum.Maintenance
                    or BedRestrictionTypeEnum.Inspection
                    or BedRestrictionTypeEnum.Safety
                    or BedRestrictionTypeEnum.Operational)
            {
                return (
                    Status: "Maintenance",
                    OccupiedByRegId: null,
                    OccupiedByPatientName: null,
                    CanCancel: false,
                    BlockReason: $"Bed {bedCode} ({bangsalName}) sedang dalam status perbaikan/maintenance."
                );
            }
        }

        return (
            Status: "Available",
            OccupiedByRegId: null,
            OccupiedByPatientName: null,
            CanCancel: true,
            BlockReason: null
        );
    }
}
