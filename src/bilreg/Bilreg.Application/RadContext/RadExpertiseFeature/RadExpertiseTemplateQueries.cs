using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.RadContext.RadExpertiseFeature;

public record RadExpertiseTemplateListQuery(
    string? Modality = null,
    string? TarifId = null,
    bool ActiveOnly = true,
    string? OwnerUserId = null,
    bool IncludeGlobal = true) : IRequest<IEnumerable<RadExpertiseTemplateDto>>;

public class RadExpertiseTemplateListHandler
    : IRequestHandler<RadExpertiseTemplateListQuery, IEnumerable<RadExpertiseTemplateDto>>
{
    private readonly IRadExpertiseTemplateDal _dal;

    public RadExpertiseTemplateListHandler(IRadExpertiseTemplateDal dal)
    {
        _dal = dal;
    }

    public Task<IEnumerable<RadExpertiseTemplateDto>> Handle(
        RadExpertiseTemplateListQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        var modality = string.IsNullOrWhiteSpace(request.Modality) ? null : request.Modality.Trim();
        var tarifId = string.IsNullOrWhiteSpace(request.TarifId) ? null : request.TarifId.Trim();
        var ownerUserId = string.IsNullOrWhiteSpace(request.OwnerUserId) ? null : request.OwnerUserId.Trim();

        var result = _dal.ListData(modality, tarifId, request.ActiveOnly, ownerUserId, request.IncludeGlobal);
        return Task.FromResult(result);
    }
}

public record RadExpertiseTemplateGetQuery(string TemplateId) : IRequest<RadExpertiseTemplateDto?>;

public class RadExpertiseTemplateGetHandler
    : IRequestHandler<RadExpertiseTemplateGetQuery, RadExpertiseTemplateDto?>
{
    private readonly IRadExpertiseTemplateDal _dal;

    public RadExpertiseTemplateGetHandler(IRadExpertiseTemplateDal dal)
    {
        _dal = dal;
    }

    public Task<RadExpertiseTemplateDto?> Handle(
        RadExpertiseTemplateGetQuery request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        if (string.IsNullOrWhiteSpace(request.TemplateId))
            return Task.FromResult<RadExpertiseTemplateDto?>(null);

        var result = _dal.GetData(request.TemplateId.Trim());
        return Task.FromResult(result);
    }
}
