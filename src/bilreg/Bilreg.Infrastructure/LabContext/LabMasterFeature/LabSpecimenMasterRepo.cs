using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.LabContext.LabMasterFeature;

public class LabSpecimenMasterRepo : ILabSpecimenMasterRepo
{
    private readonly ILabSpecimenMasterDal _dal;

    public LabSpecimenMasterRepo(ILabSpecimenMasterDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(LabSpecimenMasterModel model)
    {
        var dto = LabSpecimenMasterDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _dal.Update(dto),
                onNone: () => _dal.Insert(dto));
    }

    public MayBe<LabSpecimenMasterModel> LoadEntity(ILabSpecimenKey key)
    {
        var dto = _dal.GetData(key);
        if (dto is null)
            return MayBe<LabSpecimenMasterModel>.None;

        return MayBe.From(dto.ToModel());
    }

    public IEnumerable<LabSpecimenMasterModel> ListData()
    {
        return (_dal.ListData() ?? Enumerable.Empty<LabSpecimenMasterDto>()).Select(x => x.ToModel());
    }

    public IEnumerable<LabSpecimenMasterModel> ListData(string? search, bool? isActive = null)
    {
        return (_dal.ListData(search, isActive) ?? Enumerable.Empty<LabSpecimenMasterDto>()).Select(x => x.ToModel());
    }

    public void Delete(ILabSpecimenKey key)
    {
        _dal.Delete(key);
    }

    public bool IsUsed(ILabSpecimenKey key)
    {
        return _dal.IsUsed(key);
    }
}
