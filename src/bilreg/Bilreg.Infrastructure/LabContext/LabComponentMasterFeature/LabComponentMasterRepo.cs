using System.Globalization;
using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.LabContext.LabComponentMasterFeature;

public class LabComponentMasterRepo : ILabComponentMasterRepo
{
    private readonly ILabComponentMasterDal _dal;
    private readonly ILabComponentOptionDal? _optionDal;
    private readonly ILabComponentRefRangeDal? _refRangeDal;

    public LabComponentMasterRepo(
        ILabComponentMasterDal dal,
        ILabComponentOptionDal? optionDal = null,
        ILabComponentRefRangeDal? refRangeDal = null)
    {
        _dal = dal;
        _optionDal = optionDal;
        _refRangeDal = refRangeDal;
    }

    public void SaveChanges(LabComponentMasterModel model)
    {
        var dto = LabComponentMasterDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _dal.Update(dto),
                onNone: () => _dal.Insert(dto));

        if (_optionDal is not null)
        {
            var optionDtos = model.Options
                .Select(x => LabComponentOptionDto.FromModel(model.ComponentId, x))
                .ToList();

            _optionDal.Delete(model);
            _optionDal.Insert(optionDtos);
        }

        if (_refRangeDal is not null)
        {
            var refRangeDtos = model.ReferenceRanges
                .Select(x => LabComponentRefRangeDto.FromModel(model.ComponentId, x))
                .ToList();

            _refRangeDal.Delete(model);
            _refRangeDal.Insert(refRangeDtos);
        }
    }

    public MayBe<LabComponentMasterModel> LoadEntity(ILabComponentMasterKey key)
    {
        var dto = _dal.GetData(key);
        if (dto is null)
            return MayBe<LabComponentMasterModel>.None;

        var options = _optionDal?.ListData(key)?.Select(x => x.ToModel()).ToList();
        var refRanges = _refRangeDal?.ListData(key)?.Select(x => x.ToModel()).ToList();
        return MayBe.From(dto.ToModel(options, refRanges));
    }

    public MayBe<LabComponentMasterModel> LoadByComponentCode(string componentCode)
    {
        var dto = _dal.GetByComponentCode(componentCode);
        if (dto is null)
            return MayBe<LabComponentMasterModel>.None;

        var key = LabComponentMasterModel.Key(dto.ComponentId);
        var options = _optionDal?.ListData(key)?.Select(x => x.ToModel()).ToList();
        var refRanges = _refRangeDal?.ListData(key)?.Select(x => x.ToModel()).ToList();
        return MayBe.From(dto.ToModel(options, refRanges));
    }

    public IEnumerable<LabComponentMasterModel> ListData()
    {
        return (_dal.ListData() ?? Enumerable.Empty<LabComponentMasterDto>()).Select(x => x.ToModel());
    }

    public IEnumerable<LabComponentMasterModel> ListData(LabComponentMasterListFilter filter)
    {
        return (_dal.ListData(filter) ?? Enumerable.Empty<LabComponentMasterDto>()).Select(x => x.ToModel());
    }

    public string AllocateNextComponentId()
    {
        var maxId = _dal.GetMaxComponentId();
        var next = 1;
        if (!string.IsNullOrWhiteSpace(maxId)
            && maxId.Length == 7
            && maxId.StartsWith("MLC", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(maxId.AsSpan(3, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed))
        {
            next = parsed + 1;
        }

        if (next > 0xFFFF)
            throw new InvalidOperationException("LAB_COMPONENT_ID_EXHAUSTED: Maximum MLCXXXX sequence reached.");

        return $"MLC{next:X4}";
    }

    public void Delete(ILabComponentMasterKey key)
    {
        _optionDal?.Delete(key);
        _refRangeDal?.Delete(key);
        _dal.Delete(key);
    }

    public bool IsUsed(ILabComponentMasterKey key)
    {
        return _dal.IsUsed(key);
    }
}
