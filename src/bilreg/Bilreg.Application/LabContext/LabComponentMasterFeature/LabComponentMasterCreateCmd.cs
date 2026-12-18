using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using MediatR;

namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

public record LabComponentMasterCreateCmd(
    string? ComponentId,
    string? LoincCode,
    string ComponentCode,
    string ComponentName,
    string? ComponentNameIndonesia,
    LabResultTypeEnum ResultType,
    string DefaultUnit,
    bool IsSystem,
    bool IsActive,
    string? LoincScale = null,
    IReadOnlyList<LabComponentOptionInput>? Options = null,
    IReadOnlyList<LabReferenceRangeRuleInput>? ReferenceRanges = null)
    : IRequest<LabComponentMasterGetResponse>;

public class LabComponentMasterCreateHandler
    : IRequestHandler<LabComponentMasterCreateCmd, LabComponentMasterGetResponse>
{
    private readonly ILabComponentMasterRepo _repo;

    public LabComponentMasterCreateHandler(ILabComponentMasterRepo repo)
    {
        _repo = repo;
    }

    public Task<LabComponentMasterGetResponse> Handle(
        LabComponentMasterCreateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.ComponentCode, nameof(request.ComponentCode));
        Guard.Against.NullOrWhiteSpace(request.ComponentName, nameof(request.ComponentName));

        var componentId = string.IsNullOrWhiteSpace(request.ComponentId)
            ? _repo.AllocateNextComponentId()
            : request.ComponentId.Trim();

        var existing = _repo.LoadEntity(LabComponentMasterModel.Key(componentId));
        if (existing.HasValue)
            throw new InvalidOperationException($"LabComponentMaster '{componentId}' already exists");

        var existingByCode = _repo.LoadByComponentCode(request.ComponentCode.Trim());
        if (existingByCode.HasValue)
            throw new InvalidOperationException($"LabComponentMaster with ComponentCode '{request.ComponentCode}' already exists");

        var loincScale = LabComponentMasterSupport.ParseLoincScale(request.LoincScale);
        var options = LabComponentMasterSupport.ToOptionModels(request.Options);
        var referenceRanges = LabComponentMasterSupport.ToReferenceRangeModels(request.ReferenceRanges);

        var model = LabComponentMasterModel.Create(
            componentId,
            request.LoincCode,
            request.ComponentCode.Trim(),
            request.ComponentName.Trim(),
            request.ResultType,
            request.DefaultUnit ?? string.Empty,
            request.IsSystem,
            request.IsActive,
            request.ComponentNameIndonesia,
            loincScale,
            options,
            referenceRanges);

        _repo.SaveChanges(model);
        return Task.FromResult(LabComponentMasterSupport.ToGetResponse(model));
    }
}
