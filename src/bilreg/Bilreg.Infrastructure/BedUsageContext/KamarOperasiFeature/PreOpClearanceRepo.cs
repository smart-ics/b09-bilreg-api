using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;

public class PreOpClearanceRepo : IPreOpClearanceRepo
{
    private static readonly DateTime SentinelDate = new(3000, 1, 1);

    private readonly IPreOpClearanceDal _clearanceDal;
    private readonly IPreOpClearanceChecklistDal _checklistDal;

    public PreOpClearanceRepo(
        IPreOpClearanceDal clearanceDal,
        IPreOpClearanceChecklistDal checklistDal)
    {
        _clearanceDal = clearanceDal;
        _checklistDal = checklistDal;
    }

    public MayBe<PreOpClearanceModel> LoadEntity(string clearanceId)
    {
        var dto = _clearanceDal.GetData(clearanceId);
        if (dto is null || dto.VodDate != SentinelDate)
            return MayBe<PreOpClearanceModel>.None;

        return MayBe.From(HydrateModel(dto));
    }

    public MayBe<PreOpClearanceModel> GetLatestByScheduleOpId(string scheduleOpId)
    {
        var dto = _clearanceDal.GetLatestByScheduleOpId(scheduleOpId);
        if (dto is null)
            return MayBe<PreOpClearanceModel>.None;

        return MayBe.From(HydrateModel(dto));
    }

    public MayBe<PreOpClearanceModel> GetLatestByOrderOpId(string orderOpId)
    {
        var dto = _clearanceDal.GetLatestByOrderOpId(orderOpId);
        if (dto is null)
            return MayBe<PreOpClearanceModel>.None;

        return MayBe.From(HydrateModel(dto));
    }

    public IEnumerable<PreOpClearanceModel> ListByScheduleOpId(string scheduleOpId)
    {
        var dtos = _clearanceDal.ListByScheduleOpId(scheduleOpId);
        return dtos.Select(HydrateModel).ToList();
    }

    public IEnumerable<PreOpClearanceModel> ListPendingEmrSignOff(string? dokterOverrideId = null)
    {
        var dtos = _clearanceDal.ListPendingEmrSignOff(dokterOverrideId);
        return dtos.Select(HydrateModel).ToList();
    }

    private PreOpClearanceModel HydrateModel(PreOpClearanceDto dto)
    {
        var listItemDto = _checklistDal.ListData(dto.ClearanceId)?.ToList() ?? [];
        var items = listItemDto.Select(x => x.ToModel()).ToList();

        return dto.ToModel(items);
    }

    public int CountByScheduleOpId(string scheduleOpId)
    {
        return _clearanceDal.CountByScheduleOpId(scheduleOpId);
    }

    public void SaveChanges(PreOpClearanceModel model)
    {
        using var trans = TransHelper.NewScope();

        var existing = _clearanceDal.GetData(model.ClearanceId);
        var dto = PreOpClearanceDto.FromModel(model);
        if (existing is null)
            _clearanceDal.Insert(dto);
        else
            _clearanceDal.Update(dto);

        var listChecklist = model.ChecklistItems
            .Select((item, index) => PreOpClearanceChecklistDto.FromModel(model.ClearanceId, index + 1, item))
            .ToList();

        _checklistDal.Delete(model.ClearanceId);
        if (listChecklist.Count > 0)
            _checklistDal.Insert(listChecklist);

        trans.Complete();
    }
}
