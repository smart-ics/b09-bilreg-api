using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using MediatR;

namespace Bilreg.Application.ApotekContext.QueueFeature.UseCases;

public record CreateServicePointCmd(
    string ServicePointId,
    string LayananId,
    string DisplayName,
    string QueuePrefix,
    ServiceStageEnum ServiceStage,
    IntakeScopeEnum IntakeScope) : IRequest<PharmacyServicePointResponse>;

public record UpdateServicePointCmd(
    string ServicePointId,
    string DisplayName,
    string QueuePrefix,
    ServiceStageEnum ServiceStage,
    IntakeScopeEnum IntakeScope,
    bool Active) : IRequest<PharmacyServicePointResponse>;

public record DeleteServicePointCmd(string ServicePointId) : IRequest<Unit>;

public class ServicePointCommandsHandler :
    IRequestHandler<CreateServicePointCmd, PharmacyServicePointResponse>,
    IRequestHandler<UpdateServicePointCmd, PharmacyServicePointResponse>,
    IRequestHandler<DeleteServicePointCmd, Unit>
{
    private readonly IPharmacyServicePointRepo _repo;
    private readonly ILayananRepo _layananRepo;

    public ServicePointCommandsHandler(
        IPharmacyServicePointRepo repo,
        ILayananRepo layananRepo)
    {
        _repo = repo;
        _layananRepo = layananRepo;
    }

    public Task<PharmacyServicePointResponse> Handle(CreateServicePointCmd request, CancellationToken cancellationToken)
    {
        var key = PharmacyServicePointModel.Key(request.ServicePointId);
        if (_repo.LoadEntity(key).HasValue)
            throw new InvalidOperationException($"ServicePoint '{key.ServicePointId}' sudah terdaftar.");

        var layanan = _layananRepo.LoadEntity(LayananType.Key(request.LayananId.Trim()));
        if (!layanan.HasValue)
            throw new KeyNotFoundException($"Layanan '{request.LayananId}' tidak ditemukan.");

        var model = PharmacyServicePointModel.Create(
            request.ServicePointId,
            request.LayananId,
            request.DisplayName,
            request.QueuePrefix,
            request.ServiceStage,
            request.IntakeScope);

        _repo.SaveChanges(model);

        return Task.FromResult(ToResponse(model, layanan.Value.LayananName));
    }

    public Task<PharmacyServicePointResponse> Handle(UpdateServicePointCmd request, CancellationToken cancellationToken)
    {
        var existing = _repo.LoadEntity(PharmacyServicePointModel.Key(request.ServicePointId));
        if (!existing.HasValue)
            throw new KeyNotFoundException($"ServicePoint '{request.ServicePointId}' tidak ditemukan.");

        var model = existing.Value;
        model.Update(request.DisplayName, request.QueuePrefix, request.ServiceStage, request.IntakeScope);
        if (request.Active) model.Activate();
        else model.Deactivate();

        _repo.SaveChanges(model);

        var layanan = _layananRepo.LoadEntity(LayananType.Key(model.LayananId));
        return Task.FromResult(ToResponse(model, layanan.HasValue ? layanan.Value.LayananName : null));
    }

    public Task<Unit> Handle(DeleteServicePointCmd request, CancellationToken cancellationToken)
    {
        var key = PharmacyServicePointModel.Key(request.ServicePointId);
        var existing = _repo.LoadEntity(key);
        if (!existing.HasValue)
            throw new KeyNotFoundException($"ServicePoint '{request.ServicePointId}' tidak ditemukan.");

        if (_repo.IsInUse(key.ServicePointId))
            throw new InvalidOperationException($"ServicePoint '{key.ServicePointId}' sedang digunakan oleh Workstation atau antrean dan tidak dapat dihapus.");

        _repo.DeleteEntity(key);
        return Task.FromResult(Unit.Value);
    }

    private static PharmacyServicePointResponse ToResponse(PharmacyServicePointModel model, string? layananName)
        => new(
            model.ServicePointId,
            model.LayananId,
            model.DisplayName,
            model.QueuePrefix,
            model.Active,
            layananName,
            model.ServiceStage,
            model.IntakeScope);
}
