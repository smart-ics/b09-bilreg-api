using Ardalis.GuardClauses;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.Shared;
using MediatR;

namespace Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;

#region Query DTOs

/// <summary>
/// Query pemuatan dokumen utuh penjualan farmasi header dan seluruh baris item berdasarkan ID transaksi (DU...).
/// </summary>
public record PenjualanGetByIdQry(string PenjualanId) : IRequest<PenjualanDetailResponse?>;

/// <summary>
/// Query riwayat transaksi penjualan farmasi aktif untuk nomor registrasi pasien tertentu.
/// </summary>
public record PenjualanListByRegQry(string RegId) : IRequest<IReadOnlyList<PenjualanSummaryResponse>>;

/// <summary>
/// Query worklist operasional tagihan penjualan farmasi pada tanggal bisnis tertentu.
/// </summary>
public record PenjualanWorklistQry(
    DateOnly BusinessDate,
    int? StatusFilter = null
) : IRequest<IReadOnlyList<PenjualanSummaryResponse>>;

/// <summary>
/// Query riwayat transaksi penjualan farmasi (termasuk void) dengan filter rentang tanggal (maks 31 hari) dan paginasi.
/// </summary>
public record PenjualanHistoryQry(
    DateOnly StartDate,
    DateOnly EndDate,
    string? LayananId = null,
    int? StatusFilter = null,
    int? JenisPenjualan = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50
) : IRequest<PenjualanHistoryResponse>;

#endregion

#region Query Handlers

/// <summary>
/// Handler pemuatan dokumen utuh penjualan farmasi header dan detail.
/// </summary>
public class PenjualanGetByIdHandler : IRequestHandler<PenjualanGetByIdQry, PenjualanDetailResponse?>
{
    private readonly IPenjualanRepo _penjualanRepo;
    private readonly ITataRekeningInvoicePermissionPort? _permissionPort;
    private readonly IRegistrasiStatusPort? _registrasiStatusPort;

    public PenjualanGetByIdHandler(
        IPenjualanRepo penjualanRepo,
        ITataRekeningInvoicePermissionPort? permissionPort = null,
        IRegistrasiStatusPort? registrasiStatusPort = null)
    {
        _penjualanRepo = penjualanRepo;
        _permissionPort = permissionPort;
        _registrasiStatusPort = registrasiStatusPort;
    }

    public Task<PenjualanDetailResponse?> Handle(PenjualanGetByIdQry request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.PenjualanId, nameof(request.PenjualanId));

        var modelOpt = _penjualanRepo.LoadEntity(new PenjualanKey(request.PenjualanId));
        if (!modelOpt.HasValue)
            return Task.FromResult<PenjualanDetailResponse?>(null);

        var model = modelOpt.Value;
        var isBillingClosed = !string.IsNullOrWhiteSpace(model.TrsChargeId)
            && !(_permissionPort?.AllowsModification(model.TrsChargeId) ?? true);
        var isRegKeluar = !string.IsNullOrWhiteSpace(model.RegId)
            && (_registrasiStatusPort?.IsRegKeluar(model.RegId) ?? false);

        var response = PenjualanDetailResponse.FromModel(model, isBillingClosed, isRegKeluar);
        return Task.FromResult<PenjualanDetailResponse?>(response);
    }
}

/// <summary>
/// Handler pembacaan daftar penjualan aktif berdasarkan nomor registrasi pasien.
/// </summary>
public class PenjualanListByRegHandler : IRequestHandler<PenjualanListByRegQry, IReadOnlyList<PenjualanSummaryResponse>>
{
    private readonly IPenjualanRepo _penjualanRepo;

    public PenjualanListByRegHandler(IPenjualanRepo penjualanRepo)
    {
        _penjualanRepo = penjualanRepo;
    }

    public Task<IReadOnlyList<PenjualanSummaryResponse>> Handle(PenjualanListByRegQry request, CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.RegId, nameof(request.RegId));

        var models = _penjualanRepo.ListByReg(request.RegId);
        var responses = models.Select(PenjualanSummaryResponse.FromModel).ToList();
        return Task.FromResult<IReadOnlyList<PenjualanSummaryResponse>>(responses);
    }
}

/// <summary>
/// Handler antrean worklist operasional penjualan apotek berdasarkan tanggal bisnis dan filter status.
/// </summary>
public class PenjualanWorklistHandler : IRequestHandler<PenjualanWorklistQry, IReadOnlyList<PenjualanSummaryResponse>>
{
    private readonly IPenjualanRepo _penjualanRepo;

    public PenjualanWorklistHandler(IPenjualanRepo penjualanRepo)
    {
        _penjualanRepo = penjualanRepo;
    }

    public Task<IReadOnlyList<PenjualanSummaryResponse>> Handle(PenjualanWorklistQry request, CancellationToken cancellationToken)
    {
        var models = _penjualanRepo.ListWorklist(request.BusinessDate);

        if (request.StatusFilter.HasValue)
        {
            models = models.Where(x => (int)x.Status == request.StatusFilter.Value).ToList();
        }

        var responses = models.Select(PenjualanSummaryResponse.FromModel).ToList();
        return Task.FromResult<IReadOnlyList<PenjualanSummaryResponse>>(responses);
    }
}

/// <summary>
/// Handler riwayat DU Jual dengan validasi rentang tanggal maksimal 31 hari dan batas paginasi.
/// </summary>
public class PenjualanHistoryHandler : IRequestHandler<PenjualanHistoryQry, PenjualanHistoryResponse>
{
    private const int MaxDateRangeDays = 30;
    private const int MinPageSize = 1;
    private const int MaxPageSize = 100;
    private readonly IPenjualanRepo _penjualanRepo;

    public PenjualanHistoryHandler(IPenjualanRepo penjualanRepo)
    {
        _penjualanRepo = penjualanRepo;
    }

    public Task<PenjualanHistoryResponse> Handle(PenjualanHistoryQry request, CancellationToken cancellationToken)
    {
        if (request.EndDate < request.StartDate)
            throw new ApotekDomainException("Tanggal akhir tidak boleh lebih kecil dari tanggal awal.");

        if (request.EndDate.DayNumber - request.StartDate.DayNumber > MaxDateRangeDays)
            throw new ApotekDomainException("Rentang tanggal maksimal 31 hari.");

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, MinPageSize, MaxPageSize);

        var (items, totalCount) = _penjualanRepo.ListHistory(
            request.StartDate,
            request.EndDate,
            string.IsNullOrWhiteSpace(request.LayananId) ? null : request.LayananId.Trim(),
            request.StatusFilter,
            request.JenisPenjualan,
            string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim(),
            page,
            pageSize);

        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling((double)totalCount / pageSize);
        var response = new PenjualanHistoryResponse(items, page, pageSize, totalCount, totalPages);
        return Task.FromResult(response);
    }
}

#endregion
