using Ardalis.GuardClauses;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Application.Shared.BillingLockFeature;
using Bilreg.Domain.AccountingContext.JurnalFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TindakanFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.PaymentContext.TrsBillFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.ChargeContext.TindakanFeature.UseCases;

public record TindakanVoidCmd(string TindakanId, string UserId, string VoidReason,
    string ClientIpAddress, string UserAgent, string RegId = "") : IRequest, ITindakanKey;

public class TindakanVoidHandler : IRequestHandler<TindakanVoidCmd>
{
    private readonly ITindakanRepo _tdkRepo;
    private readonly ITataRekeningRepo _tataRekeningRepo;
    private readonly IAuditRepo _auditRepo;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly ITrsBillingRepo _trsBillingRepo;
    private readonly IJurnalRepo _jurnalRepo;
    private readonly IBillingLockValidationService _billingLockValidator;
    private readonly IOrderTdkRepo? _orderTdkRepo;

    public TindakanVoidHandler(ITindakanRepo tdkRepo,
        ITataRekeningRepo tataRekeningRepo,
        IAuditRepo auditRepo, 
        ITglJamProvider tglJamProvider, 
        ITrsBillingRepo trsBillingRepo, 
        IJurnalRepo jurnalRepo,
        IBillingLockValidationService billingLockValidator,
        IOrderTdkRepo? orderTdkRepo = null)
    {
        _tdkRepo = tdkRepo;
        _tataRekeningRepo = tataRekeningRepo;
        _auditRepo = auditRepo;
        _tglJamProvider = tglJamProvider;
        _trsBillingRepo = trsBillingRepo;
        _jurnalRepo = jurnalRepo;
        _billingLockValidator = billingLockValidator;
        _orderTdkRepo = orderTdkRepo;
    }

    public TindakanVoidHandler(ITindakanRepo tdkRepo,
        ITataRekeningRepo tataRekeningRepo,
        IAuditRepo auditRepo, 
        ITglJamProvider tglJamProvider, 
        ITrsBillingRepo trsBillingRepo, 
        IJurnalRepo jurnalRepo,
        IBillingLockValidationService billingLockValidator)
        : this(tdkRepo, tataRekeningRepo, auditRepo, tglJamProvider, trsBillingRepo, jurnalRepo, billingLockValidator, null)
    {
    }

    public TindakanVoidHandler(ITindakanRepo tdkRepo,
        IAuditRepo auditRepo, ITglJamProvider tglJamProvider, 
        ITrsBillingRepo trsBillingRepo, 
        IJurnalRepo jurnalRepo,
        ITataRekeningRepo tataRekeningRepo)
        : this(tdkRepo, tataRekeningRepo, auditRepo, tglJamProvider, trsBillingRepo, jurnalRepo, new NullBillingLockValidationService(), null)
    {
    }

    public async Task Handle(TindakanVoidCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.TindakanId);
        Guard.Against.NullOrWhiteSpace(request.UserId);
        Guard.Against.NullOrWhiteSpace(request.VoidReason);

        var tdk = _tdkRepo.LoadEntity(request)
            .Match(
                onSome: x => x,
                onNone: () => throw new KeyNotFoundException($"Tindakan {request.TindakanId} not found") 
            );

        var regId = !string.IsNullOrWhiteSpace(request.RegId) ? request.RegId : tdk.Reg.RegId;
        await _billingLockValidator.EnsureCanModifyBillingAsync(regId, cancellationToken);

        var regKey = RegModel.Key(tdk.Reg.RegId);
        var tataRekening = _tataRekeningRepo.LoadEntity(regKey).Match(
            onSome: x => x,
            onNone: () => (TataRekeningModel?)null
        );

        var snapshotJson = AuditLogSnapshotJson.Serialize(tdk);
        var occurredAt = _tglJamProvider.Now;
        tdk.Void(request.UserId, occurredAt);

        // Cari billing ID yang cocok di tataRekening (bisa exact match atau prefix match karena kolom legasi 10-char)
        var matchedBill = tataRekening?.ListTrsBill
            .FirstOrDefault(x => string.Equals(x.TrsBillingId, tdk.TindakanId, StringComparison.OrdinalIgnoreCase)
                              || x.TrsBillingId.StartsWith(tdk.TindakanId, StringComparison.OrdinalIgnoreCase)
                              || tdk.TindakanId.StartsWith(x.TrsBillingId, StringComparison.OrdinalIgnoreCase));

        var billIdToDelete = matchedBill?.TrsBillingId ?? tdk.TindakanId;

        using var trans = TransHelper.NewScope();
        if (tataRekening != null)
        {
            if (matchedBill != null)
            {
                tataRekening.DeleteBill(billIdToDelete);
            }
            else
            {
                tataRekening.EnsureCanDeleteBill();
            }
            _tataRekeningRepo.SaveChanges(tataRekening);
        }

        _tdkRepo.SaveChanges(tdk);
        _trsBillingRepo.DeleteEntity(TrsBillType.Key(billIdToDelete));
        if (!string.Equals(billIdToDelete, tdk.TindakanId, StringComparison.OrdinalIgnoreCase))
        {
            _trsBillingRepo.DeleteEntity(TrsBillType.Key(tdk.TindakanId));
        }

        _jurnalRepo.DeleteEntity(JurnalType.Key(billIdToDelete));
        if (!string.Equals(billIdToDelete, tdk.TindakanId, StringComparison.OrdinalIgnoreCase))
        {
            _jurnalRepo.DeleteEntity(JurnalType.Key(tdk.TindakanId));
        }

        if (_orderTdkRepo != null && !string.IsNullOrWhiteSpace(tdk.OrderTindakanId) && tdk.OrderTindakanId != "-")
        {
            var orderOpt = _orderTdkRepo.LoadEntity(OrderTdkModel.Key(tdk.OrderTindakanId));
            if (orderOpt.HasValue)
            {
                var order = orderOpt.Value;
                if (order.StatusOrder == StatusOrderEnum.Executed)
                {
                    order.Reopen(request.UserId, occurredAt);
                    _orderTdkRepo.SaveChanges(order);
                }

                if (!string.IsNullOrWhiteSpace(order.ReffId))
                {
                    var peerOrders = _orderTdkRepo.ListDataByChartOrder(order.ChartOrderId, order.ReffId)?.ToList() ?? [];
                    var remainingExecuted = peerOrders.FirstOrDefault(x => x.StatusOrder == StatusOrderEnum.Executed && x.OrderTdkId != order.OrderTdkId);

                    if (remainingExecuted is null)
                    {
                        _orderTdkRepo.DeleteChartOrderImple(order.ChartId, order.ReffId);
                    }
                    else
                    {
                        // Update ImpleID ke TindakanId lain yang masih Executed
                        var remainingTdk = _tdkRepo.ListData(order.Reg)?.FirstOrDefault(x => x.OrderTdkId == remainingExecuted.OrderTdkId);
                        var remainingTdkId = remainingTdk?.TindakanId ?? string.Empty;
                        _orderTdkRepo.UpsertChartOrderImple(order.ChartId, order.ReffId, remainingTdkId);
                    }
                }
            }
        }

        var audit = CreateAudit(tdk, snapshotJson, request);
        _auditRepo.SaveChanges(audit);
        trans.Complete();
    }
    
    private static AuditLog CreateAudit(TindakanModel tdk, string snapShotJson, TindakanVoidCmd cmd)
    {
        var result = AuditLog.Create(
            tdk.AuditTrail.Voided,
            actionType: "VOID",
            entityName: nameof(TindakanModel),
            entityId: tdk.TindakanId,
            reason: cmd.VoidReason,
            originalDataJson: snapShotJson,
            correlationId: tdk.Reg.RegId,
            clientIpAddress: cmd.ClientIpAddress,
            userAgent: cmd.UserAgent);
        
        return result;
    }
}
