using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public record OkPreOpClearanceEmrSignOffCommand(
    string? ClearanceId = null,
    string? OrderOpId = null,
    string DokterId = "",
    string EmrClinicalReason = ""
) : IRequest<OkPreOpClearanceEmrSignOffResponse>;

public record OkPreOpClearanceEmrSignOffResponse(
    string ClearanceId,
    string ScheduleOpId,
    string OrderOpId,
    string RegId,
    int NoUrut,
    string ClearanceStatus,
    string DokterOverrideId,
    string OverrideRecordedByUserId,
    string AlasanOverride,
    string StatusSignOffOverrideEmr,
    string EmrClinicalReason,
    DateTime EmrSignOffAt);

public class OkPreOpClearanceEmrSignOffHandler
    : IRequestHandler<OkPreOpClearanceEmrSignOffCommand, OkPreOpClearanceEmrSignOffResponse>
{
    private readonly IPreOpClearanceRepo _preOpClearanceRepo;
    private readonly IPpaRepo _ppaRepo;
    private readonly ITglJamProvider _tglJamProvider;

    public OkPreOpClearanceEmrSignOffHandler(
        IPreOpClearanceRepo preOpClearanceRepo,
        IPpaRepo ppaRepo,
        ITglJamProvider tglJamProvider)
    {
        _preOpClearanceRepo = preOpClearanceRepo;
        _ppaRepo = ppaRepo;
        _tglJamProvider = tglJamProvider;
    }

    public Task<OkPreOpClearanceEmrSignOffResponse> Handle(
        OkPreOpClearanceEmrSignOffCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        var hasClearanceId = !string.IsNullOrWhiteSpace(request.ClearanceId);
        var hasOrderOpId = !string.IsNullOrWhiteSpace(request.OrderOpId);
        if (!hasClearanceId && !hasOrderOpId)
            throw new ArgumentException("ClearanceId atau OrderOpId wajib diisi.");

        if (string.IsNullOrWhiteSpace(request.DokterId))
            throw new UnauthorizedAccessException("DokterId wajib diisi untuk sign-off EMR.");

        var dokterId = request.DokterId.Trim();
        var ppaOpt = _ppaRepo.LoadEntity(PpaType.Key(dokterId));
        if (!ppaOpt.HasValue || !ppaOpt.Value.IsDokter())
            throw new UnauthorizedAccessException(
                $"PPA Dokter dengan ID {dokterId} tidak ditemukan atau tidak berwenang melakukan sign-off EMR.");

        var clearance = LoadClearance(request, hasClearanceId);

        // Tanpa guard blokir terhadap state OpCase (EX-06 / TD-11):
        // Sign-off klinis EMR tetap diizinkan saat operasi berjalan, pemulihan, maupun selesai.
        clearance.VerifyOverrideFromEmr(dokterId, request.EmrClinicalReason, _tglJamProvider.Now);

        using (var trans = TransHelper.NewScope())
        {
            _preOpClearanceRepo.SaveChanges(clearance);
            trans.Complete();
        }

        return Task.FromResult(BuildResponse(clearance));
    }

    private PreOpClearanceModel LoadClearance(OkPreOpClearanceEmrSignOffCommand request, bool hasClearanceId)
    {
        if (hasClearanceId)
        {
            var clearanceId = request.ClearanceId!.Trim();
            var clearance = _preOpClearanceRepo.LoadEntity(clearanceId)
                .GetValueOrThrow($"Pre-Op Clearance ID {clearanceId} tidak ditemukan.");

            if (!string.IsNullOrWhiteSpace(request.OrderOpId) &&
                !string.Equals(clearance.OrderOpId, request.OrderOpId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"OrderOpId '{request.OrderOpId.Trim()}' tidak cocok dengan clearance '{clearanceId}'.");
            }

            return clearance;
        }

        var orderOpId = request.OrderOpId!.Trim();
        return _preOpClearanceRepo.GetLatestByOrderOpId(orderOpId)
            .GetValueOrThrow($"Pre-Op Clearance untuk Order Operasi ID {orderOpId} tidak ditemukan.");
    }

    private static OkPreOpClearanceEmrSignOffResponse BuildResponse(PreOpClearanceModel clearance)
    {
        return new OkPreOpClearanceEmrSignOffResponse(
            ClearanceId: clearance.ClearanceId,
            ScheduleOpId: clearance.ScheduleOpId,
            OrderOpId: clearance.OrderOpId,
            RegId: clearance.RegId,
            NoUrut: clearance.NoUrut,
            ClearanceStatus: clearance.ClearanceStatus.ToStatusCode(),
            DokterOverrideId: clearance.DokterOverrideId,
            OverrideRecordedByUserId: clearance.OverrideRecordedByUserId,
            AlasanOverride: clearance.AlasanOverride,
            StatusSignOffOverrideEmr: clearance.StatusSignOffOverrideEmr.ToStatusCode(),
            EmrClinicalReason: clearance.EmrClinicalReason,
            EmrSignOffAt: clearance.EmrSignOffAt);
    }
}
