using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabResultFeature.UseCases;

public record LabResultRecordCmd(
    string OrderId,
    string UserId,
    int ResultSource,
    IEnumerable<LabResultRecordValueDto> Values,
    string CriticalNote = "",
    IEnumerable<LabResultRecordItemInputDto>? Items = null,
    string? SnomedSpecimenCode = null)
    : IRequest;

public class LabResultRecordHandler : IRequestHandler<LabResultRecordCmd>
{
    public const string EmrLabelSourceContext = "Lab.HasilLab";

    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabResultDocumentRepo _labResultDocumentRepo;
    private readonly ILabResultScaffoldService _scaffoldService;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IEmrLabelOutboundEnqueueService? _emrLabelEnqueueService;
    private readonly ILabEmrLabelPayloadBuilder? _emrLabelPayloadBuilder;

    public LabResultRecordHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ILabResultScaffoldService scaffoldService,
        ITglJamProvider tglJamProvider,
        IEmrLabelOutboundEnqueueService? emrLabelEnqueueService,
        ILabEmrLabelPayloadBuilder? emrLabelPayloadBuilder)
    {
        _labOrderRepo = labOrderRepo;
        _labResultDocumentRepo = labResultDocumentRepo;
        _scaffoldService = scaffoldService;
        _tglJamProvider = tglJamProvider;
        _emrLabelEnqueueService = emrLabelEnqueueService;
        _emrLabelPayloadBuilder = emrLabelPayloadBuilder;
    }

    public LabResultRecordHandler(
        ILabOrderRepo labOrderRepo,
        ILabResultDocumentRepo labResultDocumentRepo,
        ILabResultScaffoldService scaffoldService,
        ITglJamProvider tglJamProvider)
        : this(labOrderRepo, labResultDocumentRepo, scaffoldService, tglJamProvider, null, null)
    {
    }

    public Task Handle(LabResultRecordCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.Null(request.Values, nameof(request.Values));

        var order = _labOrderRepo.LoadEntity(new OrderIdKey(request.OrderId))
            .GetValueOrThrow($"LabOrder '{request.OrderId}' not found");

        if (order.LabOrderStatus != LabOrderStatusEnum.Charged
            && order.LabOrderStatus != LabOrderStatusEnum.Collected
            && order.LabOrderStatus != LabOrderStatusEnum.Recorded)
            throw new InvalidOperationException(
                $"LabOrder '{request.OrderId}' berstatus {order.LabOrderStatus}; rekaman hasil hanya diperbolehkan dari Charged, Collected, atau Recorded.");

        var source = (LabResultSourceEnum)request.ResultSource;
        if (!Enum.IsDefined(typeof(LabResultSourceEnum), source))
            throw new ArgumentException("ResultSource tidak valid.", nameof(request.ResultSource));

        var scaffold = _scaffoldService.BuildFromOrder(order);
        var captures = _scaffoldService.BuildCaptures(scaffold, request.Values, request.Items, order.ServiceType);

        var occurredAt = _tglJamProvider.Now;
        var result = _labResultDocumentRepo.LoadByOrderId(request.OrderId)
            .Match(
                onSome: m => m,
                onNone: () => LabResultDocumentModel.CreateInitial(
                    request.OrderId,
                    new AuditInfoType(request.UserId, occurredAt)));

        var snomedSpecimenCode = !string.IsNullOrWhiteSpace(request.SnomedSpecimenCode)
            ? request.SnomedSpecimenCode.Trim()
            : order.Items.Select(i => i.SnomedSpecimenCode).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));

        result.RecordResult(source, captures, request.UserId, occurredAt);
        result.SetSnomedSpecimenCode(snomedSpecimenCode);
        result.SetCriticalNote(request.CriticalNote);
        result.MarkRecorded(request.UserId, occurredAt);
        order.MarkRecorded(request.UserId, occurredAt);

        using var trans = TransHelper.NewScope();
        _labOrderRepo.SaveChanges(order);
        _labResultDocumentRepo.SaveChanges(result);
        EnqueueEmrLabelIfEligible(order, result, occurredAt);
        trans.Complete();

        return Task.CompletedTask;
    }

    private void EnqueueEmrLabelIfEligible(LabOrderModel order, LabResultDocumentModel result, DateTime occurredAt)
    {
        if (_emrLabelEnqueueService is null || _emrLabelPayloadBuilder is null)
            return;

        if (!IsEligibleForEmrLabelOnRecord(order, result))
            return;

        var payload = _emrLabelPayloadBuilder.Build(order, result);
        var payloadJson = _emrLabelPayloadBuilder.Serialize(payload);
        _emrLabelEnqueueService.EnqueueOrUpdate(
            regId: payload.RegId,
            reffId: payload.ReffId,
            labelTypeId: payload.LabelTypeId,
            sourceContext: EmrLabelSourceContext,
            payloadJson: payloadJson,
            targetEndpoint: EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
            createdAt: occurredAt);
    }

    private static bool IsEligibleForEmrLabelOnRecord(LabOrderModel order, LabResultDocumentModel result)
        => order.ServiceType == LaboratoryServiceType.ClinicalPathology
           && result.ResultSource != LabResultSourceEnum.ExternalLis
           && order.OrderSource != LabOrderSourceEnum.ExternalPatient
           && !string.IsNullOrWhiteSpace(order.BillingTindakanId);

    private sealed record OrderIdKey(string OrderId) : ILabOrderKey;
}
