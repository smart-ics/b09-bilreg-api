using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using MediatR;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public record OkPreOpClearanceListPendingEmrQuery(
    string? DokterOverrideId = null) : IRequest<IEnumerable<OkPreOpClearancePendingEmrItemResponse>>;

public record OkPreOpClearancePendingEmrItemResponse(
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
    DateTime CompletedAt);

public class OkPreOpClearanceListPendingEmrHandler
    : IRequestHandler<OkPreOpClearanceListPendingEmrQuery, IEnumerable<OkPreOpClearancePendingEmrItemResponse>>
{
    private readonly IPreOpClearanceRepo _preOpClearanceRepo;

    public OkPreOpClearanceListPendingEmrHandler(IPreOpClearanceRepo preOpClearanceRepo)
    {
        _preOpClearanceRepo = preOpClearanceRepo;
    }

    public Task<IEnumerable<OkPreOpClearancePendingEmrItemResponse>> Handle(
        OkPreOpClearanceListPendingEmrQuery request,
        CancellationToken cancellationToken)
    {
        var dokterOverrideId = string.IsNullOrWhiteSpace(request.DokterOverrideId)
            ? null
            : request.DokterOverrideId.Trim();

        var items = _preOpClearanceRepo.ListPendingEmrSignOff(dokterOverrideId)
            .Select(x => new OkPreOpClearancePendingEmrItemResponse(
                ClearanceId: x.ClearanceId,
                ScheduleOpId: x.ScheduleOpId,
                OrderOpId: x.OrderOpId,
                RegId: x.RegId,
                NoUrut: x.NoUrut,
                ClearanceStatus: x.ClearanceStatus.ToStatusCode(),
                DokterOverrideId: x.DokterOverrideId,
                OverrideRecordedByUserId: x.OverrideRecordedByUserId,
                AlasanOverride: x.AlasanOverride,
                StatusSignOffOverrideEmr: x.StatusSignOffOverrideEmr.ToStatusCode(),
                CompletedAt: x.CompletedAt))
            .ToList();

        return Task.FromResult<IEnumerable<OkPreOpClearancePendingEmrItemResponse>>(items);
    }
}
