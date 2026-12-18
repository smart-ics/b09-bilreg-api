using Bilreg.Application.LabContext.LabTestDefinitionFeature;
using Bilreg.Domain.LabContext.LabTestDefinitionFeature;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.LabContext.LabTestDefinitionFeature;

public class LabTestDefinitionRepo : ILabTestDefinitionRepo
{
    private readonly ILabTestDefinitionDal _definitionDal;
    private readonly ILabTestComponentDal _componentDal;
    private readonly ILabTestComponentRefRangeDal? _refRangeDal;

    public LabTestDefinitionRepo(
        ILabTestDefinitionDal definitionDal,
        ILabTestComponentDal componentDal,
        ILabTestComponentRefRangeDal? refRangeDal = null)
    {
        _definitionDal = definitionDal;
        _componentDal = componentDal;
        _refRangeDal = refRangeDal;
    }

    public void SaveChanges(LabTestDefinitionModel model)
    {
        var dto = LabTestDefinitionDto.FromModel(model);
        LoadEntity(model)
            .Match(
                onSome: _ => _definitionDal.Update(dto),
                onNone: () => _definitionDal.Insert(dto));

        var componentDtos = model.Components
            .Select(x => LabTestComponentDto.FromModel(model.TestDefinitionId, x))
            .ToList();

        _componentDal.Delete(model);
        _componentDal.Insert(componentDtos);

        if (_refRangeDal is not null)
        {
            var refRangeDtos = model.Components
                .SelectMany(c => c.ReferenceRangeOverrides.Select(r =>
                    LabTestComponentRefRangeDto.FromModel(model.TestDefinitionId, c.SequenceNo, r)))
                .ToList();

            _refRangeDal.Delete(model);
            _refRangeDal.Insert(refRangeDtos);
        }
    }

    public MayBe<LabTestDefinitionModel> LoadEntity(ILabTestDefinitionKey key)
    {
        var dto = _definitionDal.GetData(key);
        if (dto is null)
            return MayBe<LabTestDefinitionModel>.None;

        var components = LoadComponents(key);
        return MayBe.From(dto.ToModel(components));
    }

    public IEnumerable<LabTestDefinitionModel> ListData(LabTestDefinitionListFilter filter)
    {
        return (_definitionDal.ListData(filter) ?? Enumerable.Empty<LabTestDefinitionDto>())
            .Select(dto =>
            {
                var components = LoadComponents(LabTestDefinitionModel.Key(dto.TestDefinitionId));
                return dto.ToModel(components);
            });
    }

    public IEnumerable<LabTestDefinitionListResponse> ListProjected(LabTestDefinitionListFilter filter)
    {
        return (_definitionDal.ListProjected(filter) ?? Enumerable.Empty<LabTestDefinitionViewDto>())
            .Select(x => new LabTestDefinitionListResponse(
                x.TestDefinitionId,
                x.TarifId,
                x.TarifCode,
                x.TarifName,
                x.LabTestCode,
                x.LabTestName,
                x.SpecimenType,
                x.VacutainerType,
                x.IsActive,
                x.ComponentCount,
                x.TarifPrice,
                x.ServiceType,
                x.DisciplineId,
                x.TestGroupId,
                x.SpecimenId,
                x.SnomedSpecimenCode));
    }

    public MayBe<LabTestDefinitionModel> LoadActiveByTarifId(string tarifId)
    {
        var dto = _definitionDal.GetActiveByTarifId(tarifId, null);
        if (dto is null)
            return MayBe<LabTestDefinitionModel>.None;

        var testDefinitionKey = LabTestDefinitionModel.Key(dto.TestDefinitionId);
        var components = LoadComponents(testDefinitionKey);
        return MayBe.From(dto.ToModel(components));
    }

    private List<LabTestComponentModel> LoadComponents(ILabTestDefinitionKey key)
    {
        var componentDtos = _componentDal.ListData(key)?.ToList() ?? [];
        if (componentDtos.Count == 0)
            return [];

        var refRangeBySeq = (_refRangeDal?.ListData(key) ?? Enumerable.Empty<LabTestComponentRefRangeDto>())
            .ToLookup(x => x.SequenceNo, x => x.ToModel());

        return componentDtos
            .Select(x => x.ToModel(refRangeBySeq[x.SequenceNo]))
            .ToList();
    }

    public bool HasActiveTarifConflict(string tarifId, string? excludeTestDefinitionId) =>
        _definitionDal.GetActiveByTarifId(tarifId, excludeTestDefinitionId) is not null;

    public void Delete(ILabTestDefinitionKey key)
    {
        _refRangeDal?.Delete(key);
        _componentDal.Delete(key);
        _definitionDal.Delete(key);
    }

    public bool IsUsed(ILabTestDefinitionKey key) =>
        _definitionDal.IsUsed(key);

    public string AllocateNextTestDefinitionId()
    {
        var maxId = _definitionDal.GetMaxTestDefinitionId();
        var next = 1;
        if (!string.IsNullOrWhiteSpace(maxId) && LabMasterIdFormat.IsValidLtd(maxId))
            next = LabMasterIdFormat.ParseLtdSuffix(maxId) + 1;

        if (next > 0xFFFF)
            throw new InvalidOperationException("LAB_LTD_EXHAUSTED: LabTestDefinition ID sequence exhausted.");

        return LabMasterIdFormat.FormatLtd(next);
    }
}
