using Ardalis.GuardClauses;
using Bilreg.Application.LabContext.LabOrderFeature.Integration;
using Bilreg.Application.LabContext.LabOwareFeature;
using Bilreg.Application.LabContext.LabOwareFeature.Integration;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabOwareFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using MediatR;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataTypeExtension;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabOrderFeature.UseCases;

public record LabOrderChargeCmd(string OrderId, string UserId, string? LayananLabId = null)
    : IRequest<LabOrderChargeResponse>, ILabOrderKey;

public record LabOrderChargeResponse(
    bool Success,
    string? BillingTindakanId,
    string? BillingLastError);

public class LabOrderChargeHandler : IRequestHandler<LabOrderChargeCmd, LabOrderChargeResponse>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ILabBillingIntegration _labBillingIntegration;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly ILabOwareOutboundQueueRepo _queueRepo;
    private readonly ILabOwareIntegration? _owareIntegration;
    private readonly ILabOrderBomProcessor? _labOrderBomProcessor;
    private readonly IEmrLabelOutboundEnqueueService? _emrLabelEnqueueService;
    private readonly ILabOrderEmrLabelPayloadBuilder? _emrLabelPayloadBuilder;
    private readonly IOptions<LabOptions>? _labOptions;

    public LabOrderChargeHandler(
        ILabOrderRepo labOrderRepo,
        ILabBillingIntegration labBillingIntegration,
        ITglJamProvider tglJamProvider,
        ILabOwareOutboundQueueRepo queueRepo,
        ILabOwareIntegration? owareIntegration = null,
        ILabOrderBomProcessor? labOrderBomProcessor = null,
        IEmrLabelOutboundEnqueueService? emrLabelEnqueueService = null,
        ILabOrderEmrLabelPayloadBuilder? emrLabelPayloadBuilder = null,
        IOptions<LabOptions>? labOptions = null)
    {
        _labOrderRepo = labOrderRepo;
        _labBillingIntegration = labBillingIntegration;
        _tglJamProvider = tglJamProvider;
        _queueRepo = queueRepo;
        _owareIntegration = owareIntegration;
        _labOrderBomProcessor = labOrderBomProcessor;
        _emrLabelEnqueueService = emrLabelEnqueueService;
        _emrLabelPayloadBuilder = emrLabelPayloadBuilder;
        _labOptions = labOptions;
    }

    public async Task<LabOrderChargeResponse> Handle(LabOrderChargeCmd request, CancellationToken cancellationToken)
    {
        // GUARD
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.OrderId, nameof(request.OrderId));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));

        var order = _labOrderRepo.LoadEntity(request).GetValueOrThrow($"LabOrder '{request.OrderId}' not found");
        var occurredAt = _tglJamProvider.Now;
        order.Charge(request.UserId);

        var layananLabId = ResolveLayananLabId(request.LayananLabId);
        const string layananLabName = "Laboratorium";
        var success = false;
        string? bomError = null;
        var isOwareActive = _owareIntegration == null || _owareIntegration.IsActive;

        using (var trans = TransHelper.NewScope())
        {
            if (_labOrderBomProcessor != null)
            {
                try
                {
                    var bomResult = await _labOrderBomProcessor.ValidateAndDeductOnCharge(
                        order, layananLabId, request.UserId, cancellationToken);
                    if (!bomResult.IsSuccess)
                    {
                        bomError = bomResult.ShortfallMessage;
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
                {
                    bomError = ex.Message;
                }
            }

            if (bomError == null)
            {
                try
                {
                    var billingRefId = _labBillingIntegration.ChargeOrder(order, request.UserId, occurredAt, layananLabId);
                    order.MarkCharged(billingRefId, request.UserId, occurredAt);
                    success = true;
                }
                catch (LabBillingChargeException ex)
                {
                    order.RecordBillingError(ex.Message, request.UserId, occurredAt);
                }

                if (success && isOwareActive)
                {
                    var payloadJson = $"{{\"orderId\":\"{order.OrderId}\"}}";
                    var queue = LabOwareOutboundQueueModel.CreatePending(order.OrderId, payloadJson, occurredAt);
                    order.MarkOwarePending(request.UserId, occurredAt);
                    _queueRepo.SaveChanges(queue);
                }

                if (success
                    && _emrLabelEnqueueService != null
                    && _emrLabelPayloadBuilder != null
                    && order.OrderSource != LabOrderSourceEnum.ExternalPatient)
                {
                    var effectiveRegId = !string.IsNullOrWhiteSpace(order.ExecutionRegId)
                        ? order.ExecutionRegId
                        : order.Patient?.RegId ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(effectiveRegId))
                    {
                        foreach (var item in order.Items)
                        {
                            var reffId = _emrLabelPayloadBuilder.BuildReffId(order.OrderId, item.ItemNo);
                            var labelPayloadJson = _emrLabelPayloadBuilder.BuildJson(
                                order,
                                item,
                                layananLabId,
                                layananLabName,
                                request.UserId,
                                occurredAt);
                            _emrLabelEnqueueService.EnqueueOrUpdate(
                                effectiveRegId,
                                reffId,
                                EmrLabelTypeEnum.MedicalProcedure.ToCode(),
                                LabOrderChargeEmrLabelDeliveredHandler.SOURCE_CONTEXT,
                                labelPayloadJson,
                                EmrLabelOutboundQueueModel.DefaultTargetEndpoint,
                                occurredAt);
                        }
                    }
                }

                _labOrderRepo.SaveChanges(order);
                trans.Complete();
            }
        }

        if (bomError != null)
        {
            order.RecordBillingError(bomError, request.UserId, occurredAt);
            _labOrderRepo.SaveChanges(order);
            return new LabOrderChargeResponse(false, null, bomError);
        }

        var response = new LabOrderChargeResponse(
            success,
            string.IsNullOrWhiteSpace(order.BillingTindakanId) ? null : order.BillingTindakanId,
            string.IsNullOrWhiteSpace(order.BillingLastError) ? null : order.BillingLastError);

        return response;
    }

    private string ResolveLayananLabId(string? requestLayananLabId)
    {
        if (!string.IsNullOrWhiteSpace(requestLayananLabId))
            return requestLayananLabId.Trim();

        var optionValue = _labOptions?.Value?.LayananLabId;
        if (!string.IsNullOrWhiteSpace(optionValue))
            return optionValue.Trim();

        throw new InvalidOperationException(
            "LayananLabId tidak ditemukan. Pilih Unit Lab pada workspace atau konfigurasi LabOptions:LayananLabId di appsettings.json.");
    }
}
