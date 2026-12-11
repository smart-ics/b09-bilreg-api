using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.ChargeContext.TindakanFeature;

public record OrderTdkModel : IOrderTdkKey
{
    #region CREATION
    public OrderTdkModel(
        string orderId, DateTime orderDate, 
        PasienReff pasien, RegReff reg, 
        PpaReff dokterOrder, LayananReff layanan, TarifReff tarif,
        int qty, string freeTextOrder,
        string chartId, string chartOrderId, string reffId, int noUrut,
        StatusOrderEnum statusOrder,
        AuditTrailType auditTrail)
    {
        OrderTdkId = orderId;
        OrderTdkDate = orderDate;

        Pasien = pasien;
        Reg = reg;
        DokterOrder = dokterOrder;
        Layanan = layanan;

        Tarif = tarif;
        Qty = qty <= 0 ? 1 : qty;
        FreeTextOrder = freeTextOrder;

        ChartId = chartId ?? string.Empty;
        ChartOrderId = chartOrderId ?? string.Empty;
        ReffId = reffId ?? string.Empty;
        NoUrut = noUrut;

        StatusOrder = statusOrder;
        AuditTrail = auditTrail;
    }

    // Backward-compatible constructor
    public OrderTdkModel(
        string orderId, DateTime orderDate, 
        PasienReff pasien, RegReff reg, 
        PpaReff dokterOrder, LayananReff layanan, TarifReff tarif,
        string freeTextOrder, StatusOrderEnum statusOrder,
        AuditTrailType auditTrail)
        : this(orderId, orderDate, pasien, reg, dokterOrder, layanan, tarif, 1, freeTextOrder,
               string.Empty, string.Empty, string.Empty, 0, statusOrder, auditTrail)
    {
    }

    public static OrderTdkModel Create(PasienModel pasien, PpaType dokter, 
        LayananType layanan, TarifType tarif, string userId, DateTime orderedAt = default)
    {
        Guard.Against.Null(pasien, nameof(pasien));
        Guard.Against.Null(dokter, nameof(dokter));
        Guard.Against.Null(layanan, nameof(layanan));
        Guard.Against.Null(tarif, nameof(tarif));

        if (!dokter.IsDokter())
            throw new Exception("Dokter order harus dokter");
        
        var newId = Ulid.NewUlid().ToString();
        var orderDate = orderedAt == default ? DateTime.Now : orderedAt;
        return new OrderTdkModel(newId, orderDate,
            pasien.ToReff(), RegModel.Default.ToReff(), 
            dokter.ToReff(), layanan.ToReff(), tarif.ToReff(), 1, "-",
            string.Empty, string.Empty, string.Empty, 0,
            StatusOrderEnum.Ordered,
            AuditTrailType.Create(userId, orderDate));
    }
    
    public static OrderTdkModel Create(PasienModel pasien, PpaType dokter, 
        LayananType layanan, string freeTextOrder, string userId, DateTime orderedAt = default)
    {
        Guard.Against.Null(pasien, nameof(pasien));
        Guard.Against.Null(dokter, nameof(dokter));
        Guard.Against.Null(layanan, nameof(layanan));
        Guard.Against.NullOrWhiteSpace(freeTextOrder);

        if (!dokter.IsDokter())
            throw new Exception("Dokter order harus dokter");
        
        var newId = Ulid.NewUlid().ToString();
        var orderDate = orderedAt == default ? DateTime.Now : orderedAt;
        return new OrderTdkModel(newId, orderDate,
            pasien.ToReff(), RegModel.Default.ToReff(), 
            dokter.ToReff(), layanan.ToReff(), TarifType.Default.ToReff(), 1, freeTextOrder, 
            string.Empty, string.Empty, string.Empty, 0,
            StatusOrderEnum.Ordered, AuditTrailType.Create(userId, orderDate));
    }

    public static OrderTdkModel Create(RegModel reg, PpaType dokter, 
        LayananType layanan, TarifType tarif, string userId, DateTime orderedAt = default)
    {
        Guard.Against.Null(reg);
        Guard.Against.Null(dokter);
        Guard.Against.Null(layanan);
        Guard.Against.Null(tarif);

        if (!dokter.IsDokter())
            throw new Exception("Dokter order harus dokter");
        if (!reg.IsAktif)
            throw new ArgumentException("Pasien sudah tidak aktif");            
        var newId = Ulid.NewUlid().ToString();
        var orderDate = orderedAt == default ? DateTime.Now : orderedAt;
        return new OrderTdkModel(newId, orderDate, reg.Pasien,
            reg.ToReff(), dokter.ToReff(), 
            layanan.ToReff(), tarif.ToReff(), 1, "-",
            string.Empty, string.Empty, string.Empty, 0,
            StatusOrderEnum.Ordered, 
            AuditTrailType.Create(userId, orderDate));
    }

    public static OrderTdkModel Create(RegModel reg, PpaType dokter, 
        LayananType layanan, string freeTextOrder, string userId, DateTime orderedAt = default)
    {
        Guard.Against.Null(reg);
        Guard.Against.Null(dokter);
        Guard.Against.Null(layanan);
        Guard.Against.NullOrWhiteSpace(freeTextOrder);

        if (!dokter.IsDokter())
            throw new Exception("Dokter order harus dokter");
        if (!reg.IsAktif)
            throw new ArgumentException("Pasien sudah tidak aktif");            
        var newId = Ulid.NewUlid().ToString();
        var orderDate = orderedAt == default ? DateTime.Now : orderedAt;
        return new OrderTdkModel(newId, orderDate, reg.Pasien,
            reg.ToReff(), dokter.ToReff(), 
            layanan.ToReff(), TarifType.Default.ToReff(), 1, freeTextOrder,
            string.Empty, string.Empty, string.Empty, 0,
            StatusOrderEnum.Ordered, 
            AuditTrailType.Create(userId, orderDate));
    }

    public static OrderTdkModel CreateFromEmr(
        RegModel reg,
        PpaType dokter,
        LayananType layanan,
        TarifType tarif,
        int qty,
        string keterangan,
        string chartId,
        string chartOrderId,
        string reffId,
        int noUrut,
        string userId,
        DateTime orderedAt = default)
    {
        Guard.Against.Null(reg, nameof(reg));
        Guard.Against.Null(dokter, nameof(dokter));
        Guard.Against.Null(layanan, nameof(layanan));
        Guard.Against.Null(tarif, nameof(tarif));
        Guard.Against.NegativeOrZero(qty, nameof(qty));

        if (!dokter.IsDokter())
            throw new Exception("Dokter order harus dokter");
        if (!reg.IsAktif)
            throw new ArgumentException("Pasien sudah tidak aktif");

        var newId = Ulid.NewUlid().ToString();
        var orderDate = orderedAt == default ? DateTime.Now : orderedAt;
        var freeText = string.IsNullOrWhiteSpace(keterangan) ? "-" : keterangan;

        return new OrderTdkModel(
            newId,
            orderDate,
            reg.Pasien,
            reg.ToReff(),
            dokter.ToReff(),
            layanan.ToReff(),
            tarif.ToReff(),
            qty,
            freeText,
            chartId ?? string.Empty,
            chartOrderId ?? string.Empty,
            reffId ?? string.Empty,
            noUrut,
            StatusOrderEnum.Ordered,
            AuditTrailType.Create(userId, orderDate));
    }

    public static OrderTdkModel Default => new(
        "-", new DateTime(3000,1,1), PasienModel.Default.ToReff(),
        RegModel.Default.ToReff(),PpaType.Default.ToReff(),
        LayananType.Default.ToReff(), TarifType.Default.ToReff(), 
        1, "-", string.Empty, string.Empty, string.Empty, 0,
        StatusOrderEnum.Ordered,
        AuditTrailType.Default);

    public static IOrderTdkKey Key(string id) => Default with { OrderTdkId = id };
    #endregion

    #region PROPERTIES
    public string OrderTdkId { get; init; }
    public DateTime OrderTdkDate { get; init; }
    
    public PasienReff Pasien { get; init; }
    public RegReff Reg { get; init; }
    
    public PpaReff DokterOrder { get; init; }
    public LayananReff Layanan { get; init; }
    public TarifReff Tarif { get; init; }
    public int Qty { get; private set; }
    public string FreeTextOrder { get; private set; }

    public string ChartId { get; init; }
    public string ChartOrderId { get; init; }
    public string ReffId { get; init; }
    public int NoUrut { get; init; }

    public StatusOrderEnum StatusOrder { get; private set; }

    public AuditTrailType AuditTrail { get; init; }
    #endregion

    #region BEHAVIOR
    public OrderTindakanReff ToReff() => new OrderTindakanReff(OrderTdkId, OrderTdkDate, Tarif);

    public void UpdateFromEmr(int qty, string keterangan, string userId, DateTime updatedAt = default)
    {
        if (StatusOrder != StatusOrderEnum.Ordered)
            throw new InvalidOperationException($"Hanya order berstatus Ordered yang dapat diupdate dari EMR. Status saat ini: {StatusOrder}");

        Guard.Against.NegativeOrZero(qty, nameof(qty));

        Qty = qty;
        FreeTextOrder = string.IsNullOrWhiteSpace(keterangan) ? "-" : keterangan;
        AuditTrail.Modif(userId, updatedAt);
    }

    public void Execute(string userId, DateTime executedAt = default)
    {
        if (StatusOrder != StatusOrderEnum.Ordered)
            throw new InvalidOperationException($"Hanya order berstatus Ordered yang dapat dieksekusi. Status saat ini: {StatusOrder}");

        AuditTrail.Modif(userId, executedAt);
        StatusOrder = StatusOrderEnum.Executed;
    }

    public void Reopen(string userId, DateTime reopenedAt = default)
    {
        if (StatusOrder != StatusOrderEnum.Executed)
            throw new InvalidOperationException($"Hanya order berstatus Executed yang dapat di-reopen. Status saat ini: {StatusOrder}");

        AuditTrail.Modif(userId, reopenedAt);
        StatusOrder = StatusOrderEnum.Ordered;
    }

    public void Cancel(string userId, DateTime cancelledAt = default)
    {
        if (StatusOrder != StatusOrderEnum.Ordered)
            throw new InvalidOperationException($"Hanya order berstatus Ordered yang dapat dibatalkan. Status saat ini: {StatusOrder}");

        AuditTrail.Batal(userId, cancelledAt);
        StatusOrder = StatusOrderEnum.Cancelled;
    }
    #endregion
}

public interface IOrderTdkKey
{
    string OrderTdkId { get; }
}

public record OrderTindakanReff(string OrderTdkId, DateTime OrderDate, TarifReff Tindakan);

public enum StatusOrderEnum
{ Ordered, Executed, Cancelled }
