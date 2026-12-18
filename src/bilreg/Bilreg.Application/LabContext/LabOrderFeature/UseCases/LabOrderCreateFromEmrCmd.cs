using Ardalis.GuardClauses;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.Shared.Helpers;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using MediatR;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.LabContext.LabOrderFeature.UseCases;

public record LabOrderCreateFromEmrCmd(
    string UserId,
    string EmrOrderId,
    string RegId,
    string PatientId,
    string PatientName,
    string BirthDateYmd,
    string Gender,
    List<LabOrderTarifItemInput> Items,
    string DokterPerujukId = "",
    string DokterPerujukName = "",
    string LayananPerujukId = "",
    string LayananPerujukName = "",
    string ClinicalNote = "",
    int Urgency = 0,
    bool AllowDuplicateConfirmation = false)
    : IRequest<LabOrderCreateFromEmrResponse>;

public record CreatedOrderInfo(
    string OrderId,
    string OrderNo,
    int ServiceType,
    string EmrOrderId);

public record LabOrderCreateFromEmrResponse(
    string EmrOrderId,
    int LabOrderStatus,
    string OrderNo,
    string OrderId = "",
    List<CreatedOrderInfo>? CreatedOrders = null);

public class LabOrderCreateFromEmrHandler : IRequestHandler<LabOrderCreateFromEmrCmd, LabOrderCreateFromEmrResponse>
{
    private readonly ILabOrderRepo _labOrderRepo;
    private readonly ISequencer _sequencer;
    private readonly ILabTestResolutionService _resolutionService;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IRegRepo _regRepo;
    private readonly IPpaRepo _ppaRepo;
    private readonly ILabOrderDal _labOrderDal;

    public LabOrderCreateFromEmrHandler(
        ILabOrderRepo labOrderRepo,
        ISequencer sequencer,
        ILabTestResolutionService resolutionService,
        ITglJamProvider tglJamProvider,
        IRegRepo regRepo,
        IPpaRepo ppaRepo,
        ILabOrderDal labOrderDal)
    {
        _labOrderRepo = labOrderRepo;
        _sequencer = sequencer;
        _resolutionService = resolutionService;
        _tglJamProvider = tglJamProvider;
        _regRepo = regRepo;
        _ppaRepo = ppaRepo;
        _labOrderDal = labOrderDal;
    }

    public Task<LabOrderCreateFromEmrResponse> Handle(LabOrderCreateFromEmrCmd request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        Guard.Against.NullOrWhiteSpace(request.UserId, nameof(request.UserId));
        Guard.Against.NullOrWhiteSpace(request.EmrOrderId, nameof(request.EmrOrderId));
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));
        Guard.Against.NullOrWhiteSpace(request.PatientId, nameof(request.PatientId));
        Guard.Against.NullOrWhiteSpace(request.PatientName, nameof(request.PatientName));
        Guard.Against.NullOrEmpty(request.Items, nameof(request.Items));

        // 0. Cek apakah EmrOrderId sudah pernah dibuat (single maupun split orders)
        var existingOrders = CollectExistingOrders(request.EmrOrderId);
        if (existingOrders.Count > 0)
        {
            var activeExistingOrders = existingOrders
                .Where(o => o.LabOrderStatus != LabOrderStatusEnum.Cancelled
                            && o.LabOrderStatus != LabOrderStatusEnum.Terminated
                            && !o.AuditTrail.IsVoided)
                .ToList();
            var targetOrders = activeExistingOrders.Count > 0 ? activeExistingOrders : existingOrders;

            var refOrder = targetOrders[0];
            var existingDemographics = new LabPatientDemographics(
                refOrder.Patient.Gender,
                refOrder.Patient.BirthDate,
                _tglJamProvider.Now);
            var incomingLines = LabOrderCreateHelper.MapResolvedLines(
                _resolutionService.ResolveByTarifItems(request.Items, existingDemographics));
            var incomingUrgency = (LabOrderUrgencyEnum)request.Urgency;

            if (IsPayloadUnchanged(targetOrders, incomingLines, incomingUrgency, request.ClinicalNote))
            {
                return Task.FromResult(BuildExistingResponse(request.EmrOrderId, targetOrders));
            }

            var nonOrdered = targetOrders.FirstOrDefault(o => o.LabOrderStatus != LabOrderStatusEnum.Ordered);
            if (nonOrdered is not null)
            {
                throw new InvalidOperationException(
                    $"Order lab '{nonOrdered.OrderNo}' berstatus {nonOrdered.LabOrderStatus}; perubahan item tidak diizinkan. Silakan buat order lab baru di EMR.");
            }

            var patientIdForUpdate = targetOrders[0].Patient.PatientId;
            var excludedOrderIds = targetOrders.Select(o => o.OrderId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            CheckDuplicates(patientIdForUpdate, incomingLines, request.AllowDuplicateConfirmation, excludedOrderIds);

            var updateAudit = new AuditInfoType(request.UserId, _tglJamProvider.Now);
            var updateResponse = SyncExistingOrders(
                request,
                targetOrders,
                incomingLines,
                incomingUrgency,
                updateAudit);

            return Task.FromResult(updateResponse);
        }

        // 1. Validasi status kunjungan aktif ke ADM-REG (EX-01)
        var reg = _regRepo.LoadEntity(RegModel.Key(request.RegId))
            .Match(
                onSome: x => x,
                onNone: () => null as RegModel
            );

        if (reg is null)
            throw new InvalidOperationException($"EX-01: Registrasi kunjungan '{request.RegId}' tidak ditemukan.");

        if (!reg.IsAktif)
            throw new InvalidOperationException($"EX-01: Registrasi kunjungan '{request.RegId}' sudah tidak aktif atau sudah discharge.");

        // 2. Validasi dokter perujuk ke ORG-PPA jika DokterPerujukId diisi
        var dokterPerujukName = request.DokterPerujukName;
        if (!string.IsNullOrWhiteSpace(request.DokterPerujukId))
        {
            var ppa = _ppaRepo.LoadEntity(PpaType.Key(request.DokterPerujukId))
                .Match(
                    onSome: x => x,
                    onNone: () => null as PpaType
                );

            if (ppa is null || ppa.PpaId == "-" || string.IsNullOrWhiteSpace(ppa.PpaId))
                throw new InvalidOperationException($"Dokter perujuk '{request.DokterPerujukId}' tidak ditemukan atau tidak aktif.");

            if (string.IsNullOrWhiteSpace(dokterPerujukName))
                dokterPerujukName = ppa.PpaName;
        }

        var audit = new AuditInfoType(request.UserId, _tglJamProvider.Now);
        var patientId = !string.IsNullOrWhiteSpace(reg?.Pasien?.PasienId) && reg.Pasien.PasienId != "-"
            ? reg.Pasien.PasienId
            : request.PatientId;
        var patientName = !string.IsNullOrWhiteSpace(reg?.Pasien?.PasienName) && reg.Pasien.PasienName != "-"
            ? reg.Pasien.PasienName
            : request.PatientName;
        var birthDateYmd = reg?.Pasien?.TglLahir != null && reg.Pasien.TglLahir.Year != 3000
            ? reg.Pasien.TglLahir.ToString("yyyy-MM-dd")
            : request.BirthDateYmd;
        var gender = !string.IsNullOrWhiteSpace(reg?.Pasien?.Gender) && reg.Pasien.Gender != "-"
            ? reg.Pasien.Gender
            : request.Gender;
        var snapshot = LabOrderCreateHelper.BuildSnapshot(
            request.RegId,
            patientId,
            patientName,
            birthDateYmd,
            gender,
            audit.Timestamp);
        var demographics = new LabPatientDemographics(
            snapshot.Gender,
            snapshot.BirthDate,
            audit.Timestamp);
        var lines = LabOrderCreateHelper.MapResolvedLines(
            _resolutionService.ResolveByTarifItems(request.Items, demographics));

        // 3. Deteksi tes duplikat 24 jam (EX-05)
        CheckDuplicates(patientId, lines, request.AllowDuplicateConfirmation, excludedOrderIds: null);

        var groupedLines = lines
            .GroupBy(x => x.Item.ServiceType)
            .OrderBy(g => g.Key)
            .ToList();

        var urgency = (LabOrderUrgencyEnum)request.Urgency;
        LabOrderCreateFromEmrResponse response;

        using (var trans = TransHelper.NewScope())
        {
            if (groupedLines.Count == 1)
            {
                var singleGroup = groupedLines[0];
                var orderNo = LabOrderCreateHelper.NextOrderNo(_sequencer);
                var order = LabOrderModel.CreateFromEmr(
                    request.EmrOrderId,
                    snapshot,
                    singleGroup.ToList(),
                    orderNo,
                    audit,
                    request.DokterPerujukId,
                    dokterPerujukName,
                    request.LayananPerujukId,
                    request.LayananPerujukName,
                    request.ClinicalNote,
                    urgency,
                    singleGroup.Key);

                _labOrderRepo.SaveChanges(order);
                trans.Complete();

                var createdOrders = new List<CreatedOrderInfo>
                {
                    new(order.OrderId, order.OrderNo, (int)order.ServiceType, order.EmrOrderId)
                };
                response = new LabOrderCreateFromEmrResponse(
                    order.EmrOrderId,
                    (int)order.LabOrderStatus,
                    order.OrderNo,
                    order.OrderId,
                    createdOrders);
            }
            else
            {
                var createdOrders = new List<LabOrderModel>();
                foreach (var group in groupedLines)
                {
                    var suffix = LabOrderCreateHelper.GetServiceTypeSuffix(group.Key);
                    var subEmrOrderId = $"{request.EmrOrderId}-{suffix}";
                    var subOrderNo = LabOrderCreateHelper.NextOrderNo(_sequencer);
                    var subOrder = LabOrderModel.CreateFromEmr(
                        subEmrOrderId,
                        snapshot,
                        group.ToList(),
                        subOrderNo,
                        audit,
                        request.DokterPerujukId,
                        dokterPerujukName,
                        request.LayananPerujukId,
                        request.LayananPerujukName,
                        request.ClinicalNote,
                        urgency,
                        group.Key);

                    _labOrderRepo.SaveChanges(subOrder);
                    createdOrders.Add(subOrder);
                }

                trans.Complete();

                var primary = createdOrders.First();
                var createdOrderInfos = createdOrders
                    .Select(o => new CreatedOrderInfo(o.OrderId, o.OrderNo, (int)o.ServiceType, o.EmrOrderId))
                    .ToList();

                response = new LabOrderCreateFromEmrResponse(
                    request.EmrOrderId,
                    (int)primary.LabOrderStatus,
                    primary.OrderNo,
                    primary.OrderId,
                    createdOrderInfos);
            }
        }

        return Task.FromResult(response);
    }

    private List<LabOrderModel> CollectExistingOrders(string emrOrderId)
    {
        var result = new List<LabOrderModel>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        _labOrderRepo.LoadByEmrOrderId(emrOrderId).Match(
            onSome: x =>
            {
                if (seenIds.Add(x.OrderId))
                    result.Add(x);
            },
            onNone: () => { });

        var splitOrders = _labOrderRepo.ListByEmrOrderIdPrefix(emrOrderId);
        if (splitOrders is not null)
        {
            foreach (var order in splitOrders)
            {
                if (seenIds.Add(order.OrderId))
                    result.Add(order);
            }
        }

        return result;
    }

    private static bool IsPayloadUnchanged(
        IReadOnlyList<LabOrderModel> existingOrders,
        IReadOnlyList<LabOrderModel.ResolvedOrderLine> incomingLines,
        LabOrderUrgencyEnum requestUrgency,
        string requestClinicalNote)
    {
        var normalizedNote = (requestClinicalNote ?? string.Empty).Trim();
        var groupedIncoming = incomingLines
            .GroupBy(x => x.Item.ServiceType)
            .ToDictionary(g => g.Key, g => g.ToList());

        var existingByServiceType = new Dictionary<LaboratoryServiceType, LabOrderModel>();
        foreach (var order in existingOrders)
        {
            if (existingByServiceType.ContainsKey(order.ServiceType))
                return false;
            existingByServiceType[order.ServiceType] = order;
        }

        if (existingByServiceType.Count != groupedIncoming.Count)
            return false;

        foreach (var (serviceType, groupLines) in groupedIncoming)
        {
            if (!existingByServiceType.TryGetValue(serviceType, out var existingOrder))
                return false;

            if ((existingOrder.ClinicalNote ?? string.Empty).Trim() != normalizedNote)
                return false;

            var effectiveUrgency = (requestUrgency == LabOrderUrgencyEnum.Cito || groupLines.Any(l => l.Item.IsCito))
                ? LabOrderUrgencyEnum.Cito
                : LabOrderUrgencyEnum.Rutin;

            if (existingOrder.Urgency != effectiveUrgency)
                return false;

            var existingItems = existingOrder.Items
                .Select(i => (TarifId: i.TarifId ?? string.Empty, i.Urgency))
                .OrderBy(x => x.TarifId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Urgency)
                .ToList();

            var incomingItems = groupLines
                .Select(l => (
                    TarifId: l.Item.TarifId ?? string.Empty,
                    Urgency: requestUrgency == LabOrderUrgencyEnum.Cito ? LabOrderUrgencyEnum.Cito : l.Item.Urgency))
                .OrderBy(x => x.TarifId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Urgency)
                .ToList();

            if (existingItems.Count != incomingItems.Count)
                return false;

            for (var i = 0; i < existingItems.Count; i++)
            {
                if (!string.Equals(existingItems[i].TarifId, incomingItems[i].TarifId, StringComparison.OrdinalIgnoreCase)
                    || existingItems[i].Urgency != incomingItems[i].Urgency)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static LabOrderCreateFromEmrResponse BuildExistingResponse(
        string emrOrderId,
        IReadOnlyList<LabOrderModel> orders)
    {
        var primary = orders[0];
        var createdOrders = orders
            .Select(o => new CreatedOrderInfo(o.OrderId, o.OrderNo, (int)o.ServiceType, o.EmrOrderId))
            .ToList();

        return new LabOrderCreateFromEmrResponse(
            orders.Count == 1 ? primary.EmrOrderId : emrOrderId,
            (int)primary.LabOrderStatus,
            primary.OrderNo,
            primary.OrderId,
            createdOrders);
    }

    private void CheckDuplicates(
        string patientId,
        IReadOnlyList<LabOrderModel.ResolvedOrderLine> lines,
        bool allowDuplicateConfirmation,
        IReadOnlySet<string>? excludedOrderIds)
    {
        var activeTests = _labOrderDal.ListActiveTestsByPatientWithinHours(patientId, 24, _tglJamProvider.Now)?.ToList() ?? [];
        if (excludedOrderIds is { Count: > 0 })
        {
            activeTests = activeTests.Where(a => !excludedOrderIds.Contains(a.OrderId)).ToList();
        }

        if (activeTests.Count == 0)
            return;

        var duplicates = activeTests
            .Where(a => lines.Any(l =>
                (!string.IsNullOrWhiteSpace(a.TestDefinitionId) && a.TestDefinitionId == l.Item.TestDefinitionId) ||
                (!string.IsNullOrWhiteSpace(a.LabTestCode) && a.LabTestCode == l.Item.LabTestCode)))
            .ToList();

        if (duplicates.Count > 0 && !allowDuplicateConfirmation)
        {
            var matchingLines = lines.Where(l => duplicates.Any(a =>
                (!string.IsNullOrWhiteSpace(a.TestDefinitionId) && a.TestDefinitionId == l.Item.TestDefinitionId) ||
                (!string.IsNullOrWhiteSpace(a.LabTestCode) && a.LabTestCode == l.Item.LabTestCode))).ToList();
            var dupNames = duplicates.Select(d => d.LabTestName)
                .Concat(matchingLines.Select(l => l.Item.TarifName))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct()
                .ToList();
            var dupOrderNos = duplicates.Select(d => string.IsNullOrWhiteSpace(d.OrderNo) ? d.OrderId : d.OrderNo).Distinct().ToList();
            var namesJoined = string.Join(", ", dupNames);
            var ordersJoined = string.Join(", ", dupOrderNos);
            throw new DuplicateLabOrderWarningException(
                dupNames,
                dupOrderNos,
                $"EX-05: Peringatan duplikasi tes laboratorium dalam 24 jam terakhir untuk pasien ini. Pemeriksaan '{namesJoined}' telah dipesan pada order sebelumnya: {ordersJoined}. Konfirmasikan atau berikan justifikasi medis.");
        }
    }

    private LabOrderCreateFromEmrResponse SyncExistingOrders(
        LabOrderCreateFromEmrCmd request,
        IReadOnlyList<LabOrderModel> targetOrders,
        IReadOnlyList<LabOrderModel.ResolvedOrderLine> incomingLines,
        LabOrderUrgencyEnum urgency,
        AuditInfoType audit)
    {
        var groupedLines = incomingLines
            .GroupBy(x => x.Item.ServiceType)
            .OrderBy(g => g.Key)
            .ToList();

        var existingByServiceType = targetOrders.ToDictionary(o => o.ServiceType);
        var incomingServiceTypes = groupedLines.Select(g => g.Key).ToHashSet();
        var resultingOrders = new List<LabOrderModel>();
        var snapshot = targetOrders[0].Patient;
        var dokterPerujukName = !string.IsNullOrWhiteSpace(request.DokterPerujukName)
            ? request.DokterPerujukName
            : targetOrders[0].DokterPerujukName;

        using (var trans = TransHelper.NewScope())
        {
            foreach (var group in groupedLines)
            {
                if (existingByServiceType.TryGetValue(group.Key, out var existing))
                {
                    existing.UpdateItems(
                        group.ToList(),
                        urgency,
                        request.ClinicalNote,
                        request.UserId,
                        audit.Timestamp);
                    _labOrderRepo.SaveChanges(existing);
                    resultingOrders.Add(existing);
                }
                else
                {
                    var suffix = LabOrderCreateHelper.GetServiceTypeSuffix(group.Key);
                    var subEmrOrderId = $"{request.EmrOrderId}-{suffix}";
                    var subOrderNo = LabOrderCreateHelper.NextOrderNo(_sequencer);
                    var subOrder = LabOrderModel.CreateFromEmr(
                        subEmrOrderId,
                        snapshot,
                        group.ToList(),
                        subOrderNo,
                        audit,
                        request.DokterPerujukId,
                        dokterPerujukName,
                        request.LayananPerujukId,
                        request.LayananPerujukName,
                        request.ClinicalNote,
                        urgency,
                        group.Key);
                    _labOrderRepo.SaveChanges(subOrder);
                    resultingOrders.Add(subOrder);
                }
            }

            foreach (var existing in targetOrders)
            {
                if (!incomingServiceTypes.Contains(existing.ServiceType))
                {
                    existing.Cancel(
                        request.UserId,
                        "Dibatalkan otomatis karena perubahan item order dari EMR",
                        audit.Timestamp);
                    _labOrderRepo.SaveChanges(existing);
                }
            }

            trans.Complete();
        }

        return BuildExistingResponse(request.EmrOrderId, resultingOrders);
    }
}
