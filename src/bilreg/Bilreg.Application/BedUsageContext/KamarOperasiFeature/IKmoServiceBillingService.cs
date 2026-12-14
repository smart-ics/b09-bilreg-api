using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Application.ChargeContext.TarifFeature;
using Bilreg.Application.ChargeContext.TindakanFeature.UseCases;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using MediatR;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature;

public interface IKmoServiceBillingService
{
    Task<IReadOnlyList<string>> PostServiceBillingAsync(
        OpCaseModel opCase,
        OrderOpModel orderOp,
        ScheduleOpModel? scheduleOp,
        IReadOnlyList<string> tariffIds,
        string actorId,
        CancellationToken cancellationToken = default);
}

public sealed class KmoServiceBillingService : IKmoServiceBillingService
{
    private readonly IMediator _mediator;
    private readonly INilaiTarifRepo _nilaiTarifRepo;
    private readonly IKamarRepo _kamarRepo;
    private readonly IBangsalRepo _bangsalRepo;

    public KmoServiceBillingService(
        IMediator mediator,
        INilaiTarifRepo nilaiTarifRepo,
        IKamarRepo kamarRepo,
        IBangsalRepo bangsalRepo)
    {
        _mediator = mediator;
        _nilaiTarifRepo = nilaiTarifRepo;
        _kamarRepo = kamarRepo;
        _bangsalRepo = bangsalRepo;
    }

    public async Task<IReadOnlyList<string>> PostServiceBillingAsync(
        OpCaseModel opCase,
        OrderOpModel orderOp,
        ScheduleOpModel? scheduleOp,
        IReadOnlyList<string> tariffIds,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        var distinctTariffIds = tariffIds
            .Where(x => !string.IsNullOrWhiteSpace(x) && x != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (distinctTariffIds.Count == 0)
            return [];

        var layananId = orderOp.LayananPengorder?.LayananId ?? string.Empty;
        if (scheduleOp is not null && !string.IsNullOrWhiteSpace(scheduleOp.KamarOp?.KamarId) && scheduleOp.KamarOp.KamarId != "-")
        {
            var kamar = _kamarRepo.LoadEntity(KamarType.Key(scheduleOp.KamarOp.KamarId)).GetValueOrDefault();
            if (kamar is not null && !string.IsNullOrWhiteSpace(kamar.Bangsal?.BangsalId) && kamar.Bangsal.BangsalId != "-")
            {
                var bangsal = _bangsalRepo.LoadEntity(BangsalType.Key(kamar.Bangsal.BangsalId)).GetValueOrDefault();
                if (bangsal is not null && !string.IsNullOrWhiteSpace(bangsal.Layanan?.LayananId))
                    layananId = bangsal.Layanan.LayananId;
            }
        }

        if (string.IsNullOrWhiteSpace(layananId) || layananId == "-")
            return [];

        var postedIds = new List<string>();
        foreach (var tariffId in distinctTariffIds)
        {
            var nilaiTarifOpt = _nilaiTarifRepo.LoadFirstActiveRate(TarifType.Key(tariffId));
            if (!nilaiTarifOpt.HasValue)
                continue;

            var result = await _mediator.Send(new TdkCreateTindakanCmd(
                RegId: opCase.Reg.RegId,
                LayananId: layananId,
                NilaiTarifId: nilaiTarifOpt.Value.NilaiTarifId,
                UserId: actorId,
                ListPpa: [],
                SkipAutoBom: true), cancellationToken);

            postedIds.Add(result.TindakanId);
        }

        return postedIds;
    }
}
