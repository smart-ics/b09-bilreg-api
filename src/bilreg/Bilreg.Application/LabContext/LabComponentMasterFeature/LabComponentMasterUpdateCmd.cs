using Ardalis.GuardClauses;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabComponentMasterFeature;

public record LabComponentMasterUpdateCmd(
    string ComponentId,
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
    : IRequest<LabComponentMasterGetResponse>, ILabComponentMasterKey;

public class LabComponentMasterUpdateHandler
    : IRequestHandler<LabComponentMasterUpdateCmd, LabComponentMasterGetResponse>
{
    private readonly ILabComponentMasterRepo _repo;

    public LabComponentMasterUpdateHandler(ILabComponentMasterRepo repo)
    {
        _repo = repo;
    }

    public Task<LabComponentMasterGetResponse> Handle(
        LabComponentMasterUpdateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.ComponentId, nameof(request.ComponentId));
        Guard.Against.NullOrWhiteSpace(request.ComponentCode, nameof(request.ComponentCode));
        Guard.Against.NullOrWhiteSpace(request.ComponentName, nameof(request.ComponentName));

        var existing = _repo.LoadEntity(request)
            .GetValueOrThrow($"LabComponentMaster '{request.ComponentId}' not found");

        var existingByCode = _repo.LoadByComponentCode(request.ComponentCode.Trim());
        if (existingByCode.HasValue && existingByCode.Value.ComponentId != existing.ComponentId)
            throw new InvalidOperationException($"LabComponentMaster with ComponentCode '{request.ComponentCode}' already exists");

        var loincScale = LabComponentMasterSupport.ParseLoincScale(request.LoincScale);
        var options = LabComponentMasterSupport.ToOptionModels(request.Options);
        var referenceRanges = LabComponentMasterSupport.ToReferenceRangeModels(request.ReferenceRanges);

        var updated = existing.ApplyUpdate(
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

        _repo.SaveChanges(updated);
        return Task.FromResult(LabComponentMasterSupport.ToGetResponse(updated));
    }
}
