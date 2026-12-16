using Ardalis.GuardClauses;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Domain.InventoryContext.RequestStokFeature;

public class RequestStokModel : IRequestStokKey
{
    #region CREATION
    public RequestStokModel(
        string requestStokId,
        BrgReff brg,
        LayananReff layanan,
        decimal requestQty,
        decimal receivedQty,
        bool isClosed,
        SatuanReff satuan,
        GroupRekDkType groupRekDk,
        DateTime lastRequestDate,
        AuditTrailType auditTrail,
        RequestStokPriorityEnum priority = RequestStokPriorityEnum.Cito)
    {
        RequestStokId = requestStokId;
        Brg = brg;
        Layanan = layanan;
        RequestQty = requestQty;
        ReceivedQty = receivedQty;
        IsClosed = isClosed;
        Satuan = satuan;
        GroupRekDk = groupRekDk;
        LastRequestDate = lastRequestDate;
        AuditTrail = auditTrail;
        Priority = priority;
    }

    public static RequestStokModel Create(
        IBrg brg,
        LayananType layanan,
        decimal requestQty,
        SatuanType satuan,
        string userId,
        DateTime? timestamp = null,
        RequestStokPriorityEnum priority = RequestStokPriorityEnum.Cito)
    {
        Guard.Against.Null(brg, nameof(brg));
        Guard.Against.Null(layanan, nameof(layanan));
        Guard.Against.Null(satuan, nameof(satuan));

        return Create(
            brg.ToReff(),
            layanan.ToReff(),
            requestQty,
            satuan.ToReff(),
            brg.GroupRekDk,
            userId,
            timestamp,
            priority);
    }

    public static RequestStokModel Create(
        BrgReff brg,
        LayananReff layanan,
        decimal requestQty,
        SatuanReff satuan,
        GroupRekDkType groupRekDk,
        string userId,
        DateTime? timestamp = null,
        RequestStokPriorityEnum priority = RequestStokPriorityEnum.Cito)
    {
        Guard.Against.Null(brg, nameof(brg));
        Guard.Against.Null(layanan, nameof(layanan));
        Guard.Against.Null(satuan, nameof(satuan));
        Guard.Against.Null(groupRekDk, nameof(groupRekDk));
        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        if (requestQty <= 0)
            throw new ArgumentException("Qty harus lebih besar dari 0", nameof(requestQty));

        var now = timestamp ?? DateTime.Now;
        var newId = Ulid.NewUlid().ToString();
        var auditTrail = AuditTrailType.Create(userId.Trim(), now);

        return new RequestStokModel(
            newId,
            brg,
            layanan,
            requestQty,
            0m,
            false,
            satuan,
            groupRekDk,
            now,
            auditTrail,
            priority);
    }

    public static IRequestStokKey Key(string id) => new RequestStokKey(id);

    public static RequestStokModel Default => new(
        "-",
        new BrgReff("-", "-"),
        LayananReff.Default,
        0m,
        0m,
        false,
        SatuanReff.Default,
        GroupRekDkType.Default,
        new DateTime(3000, 1, 1),
        AuditTrailType.Default);
    #endregion

    #region PROPERTIES
    public string RequestStokId { get; private set; }
    public BrgReff Brg { get; private set; }
    public LayananReff Layanan { get; private set; }
    public decimal RequestQty { get; private set; }
    public decimal ReceivedQty { get; private set; }
    public bool IsClosed { get; private set; }
    public decimal OutstandingQty => Math.Max(0m, RequestQty - ReceivedQty);

    public SatuanReff Satuan { get; private set; }
    public GroupRekDkType GroupRekDk { get; private set; }

    public DateTime LastRequestDate { get; private set; }
    public AuditTrailType AuditTrail { get; private set; }
    public RequestStokPriorityEnum Priority { get; private set; }
    #endregion

    #region BEHAVIOR
    public void AddRequest(decimal qty, string? userId = null, DateTime? timestamp = null)
        => AddRequest(qty, RequestStokPriorityEnum.Cito, userId, timestamp);

    public void AddRequest(
        decimal qty,
        RequestStokPriorityEnum priority,
        string? userId = null,
        DateTime? timestamp = null)
    {
        if (qty <= 0)
            throw new ArgumentException("Qty harus lebih besar dari 0", nameof(qty));

        var now = timestamp ?? DateTime.Now;

        if (IsClosed)
        {
            RequestQty = qty;
            ReceivedQty = 0m;
            IsClosed = false;
            Priority = priority;
        }
        else
        {
            RequestQty += qty;
            if (priority == RequestStokPriorityEnum.Cito)
                Priority = RequestStokPriorityEnum.Cito;
        }

        LastRequestDate = now;

        if (!string.IsNullOrWhiteSpace(userId))
            AuditTrail.Modif(userId.Trim(), now);
    }

    public void Receive(decimal qty, string userId, DateTime? timestamp = null)
    {
        if (qty <= 0)
            throw new ArgumentException("Qty harus lebih besar dari 0", nameof(qty));

        Guard.Against.NullOrWhiteSpace(userId, nameof(userId));

        var now = timestamp ?? DateTime.Now;
        ReceivedQty += qty;

        if (ReceivedQty >= RequestQty)
            IsClosed = true;

        AuditTrail.Modif(userId.Trim(), now);
    }

    public void Close(string? userId = null, DateTime? timestamp = null)
    {
        IsClosed = true;

        if (!string.IsNullOrWhiteSpace(userId))
        {
            var now = timestamp ?? DateTime.Now;
            AuditTrail.Modif(userId.Trim(), now);
        }
    }
    #endregion

    private sealed record RequestStokKey(string RequestStokId) : IRequestStokKey;
}

public interface IRequestStokKey
{
    string RequestStokId { get; }
}
