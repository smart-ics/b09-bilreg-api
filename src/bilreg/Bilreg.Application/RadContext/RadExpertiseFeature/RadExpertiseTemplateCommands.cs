using Ardalis.GuardClauses;
using Bilreg.Domain.RadContext.RadExpertiseFeature;
using Bilreg.Domain.Shared.Helpers;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.RadContext.RadExpertiseFeature;

public record RadExpertiseTemplateCreateCmd(
    string TemplateName,
    string Modality,
    string? TarifId = null,
    string? TarifName = null,
    string? FindingsTemplate = null,
    string? ImpressionTemplate = null,
    string? RecommendationTemplate = null,
    string? UserId = null,
    string? OwnerUserId = null) : IRequest<RadExpertiseTemplateDto>;

public class RadExpertiseTemplateCreateHandler
    : IRequestHandler<RadExpertiseTemplateCreateCmd, RadExpertiseTemplateDto>
{
    private readonly IRadExpertiseTemplateDal _dal;
    private readonly ISequencer _sequencer;
    private readonly ITglJamProvider _tglJamProvider;

    public RadExpertiseTemplateCreateHandler(
        IRadExpertiseTemplateDal dal,
        ISequencer sequencer,
        ITglJamProvider tglJamProvider)
    {
        _dal = dal;
        _sequencer = sequencer;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadExpertiseTemplateDto> Handle(
        RadExpertiseTemplateCreateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        var templateId = $"{RadExpertiseTemplateModel.TemplateNoPrefix}{_sequencer.GetNextNoUrut(RadExpertiseTemplateModel.TemplateNoPrefix):D7}";
        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        var audit = new AuditInfoType(actor, _tglJamProvider.Now);

        var model = RadExpertiseTemplateModel.Create(
            templateId: templateId,
            templateName: request.TemplateName,
            modality: request.Modality,
            tarifId: request.TarifId,
            tarifName: request.TarifName,
            findingsTemplate: request.FindingsTemplate,
            impressionTemplate: request.ImpressionTemplate,
            recommendationTemplate: request.RecommendationTemplate,
            created: audit,
            ownerUserId: request.OwnerUserId);

        var dto = RadExpertiseTemplateDto.FromModel(model);
        _dal.Insert(dto);
        return Task.FromResult(dto);
    }
}

public record RadExpertiseTemplateUpdateCmd(
    string TemplateId,
    string TemplateName,
    string Modality,
    string? TarifId = null,
    string? TarifName = null,
    string? FindingsTemplate = null,
    string? ImpressionTemplate = null,
    string? RecommendationTemplate = null,
    bool IsActive = true,
    string? UserId = null,
    string? OwnerUserId = null) : IRequest<RadExpertiseTemplateDto>;

public class RadExpertiseTemplateUpdateHandler
    : IRequestHandler<RadExpertiseTemplateUpdateCmd, RadExpertiseTemplateDto>
{
    private readonly IRadExpertiseTemplateDal _dal;
    private readonly ITglJamProvider _tglJamProvider;

    public RadExpertiseTemplateUpdateHandler(
        IRadExpertiseTemplateDal dal,
        ITglJamProvider tglJamProvider)
    {
        _dal = dal;
        _tglJamProvider = tglJamProvider;
    }

    public Task<RadExpertiseTemplateDto> Handle(
        RadExpertiseTemplateUpdateCmd request,
        CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        if (string.IsNullOrWhiteSpace(request.TemplateId))
            throw new ArgumentException("TemplateId wajib diisi.", nameof(request.TemplateId));

        var existing = _dal.GetData(request.TemplateId.Trim())
            ?? throw new KeyNotFoundException($"Template ekspertise '{request.TemplateId}' tidak ditemukan.");

        var model = existing.ToModel();
        var actor = string.IsNullOrWhiteSpace(request.UserId) ? "SYSTEM" : request.UserId.Trim();
        var audit = new AuditInfoType(actor, _tglJamProvider.Now);

        model.Update(
            templateName: request.TemplateName,
            modality: request.Modality,
            tarifId: request.TarifId,
            tarifName: request.TarifName,
            findingsTemplate: request.FindingsTemplate,
            impressionTemplate: request.ImpressionTemplate,
            recommendationTemplate: request.RecommendationTemplate,
            isActive: request.IsActive,
            updated: audit,
            ownerUserId: request.OwnerUserId);

        var dto = RadExpertiseTemplateDto.FromModel(model);
        _dal.Update(dto);
        return Task.FromResult(dto);
    }
}

public record RadExpertiseTemplateDeleteCmd(string TemplateId) : IRequest;

public class RadExpertiseTemplateDeleteHandler : IRequestHandler<RadExpertiseTemplateDeleteCmd>
{
    private readonly IRadExpertiseTemplateDal _dal;

    public RadExpertiseTemplateDeleteHandler(IRadExpertiseTemplateDal dal)
    {
        _dal = dal;
    }

    public Task Handle(RadExpertiseTemplateDeleteCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));

        if (string.IsNullOrWhiteSpace(request.TemplateId))
            throw new ArgumentException("TemplateId wajib diisi.", nameof(request.TemplateId));

        var id = request.TemplateId.Trim();
        var existing = _dal.GetData(id)
            ?? throw new KeyNotFoundException($"Template ekspertise '{id}' tidak ditemukan.");

        _dal.Delete(existing.TemplateId);
        return Task.CompletedTask;
    }
}
