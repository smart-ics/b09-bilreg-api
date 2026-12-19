using Bilreg.Application.InventoryContext.LogistikMedisFeature.UseCases;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nuna.Lib.ActionResultHelper;

namespace Bilreg.Api.Controllers.InventoryContext.LogistikMedisFeature;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class LogistikMedisController : ControllerBase
{
    private readonly IMediator _mediator;

    public LogistikMedisController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("stok-kanvas/{layananId}")]
    public async Task<IActionResult> StokKanvas(
        string layananId,
        [FromQuery] string? keyword = null,
        [FromQuery] string? groupRekDk = null)
    {
        var query = new LogistikMedisStokKanvasQuery(layananId, keyword, groupRekDk);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("stok-lintas-unit")]
    public async Task<IActionResult> StokLintasUnit(
        [FromQuery] string? brgIds = null,
        [FromQuery] string? excludeLayananId = null)
    {
        var parsedBrgIds = (brgIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var query = new LogistikMedisCrossUnitStockQuery(parsedBrgIds, excludeLayananId);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("order-mutasi/masuk/{layananTujuanId}/{tglYmd1}/{tglYmd2}")]
    public async Task<IActionResult> ListIncomingOrderMutasi(string layananTujuanId, string tglYmd1, string tglYmd2)
    {
        var query = new LogistikMedisIncomingOrderMutasiListQuery(layananTujuanId, tglYmd1, tglYmd2);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("order-mutasi/approval/{tglYmd1}/{tglYmd2}")]
    public async Task<IActionResult> ListApprovalQueue(
        string tglYmd1,
        string tglYmd2,
        [FromQuery] string? layananOrderIds = null,
        [FromQuery] string? scope = null)
    {
        var allServicesRequested = string.Equals(scope, "AllServices", StringComparison.OrdinalIgnoreCase);
        var allServicesAuthorized = allServicesRequested && (User.IsInRole("CELESTIAL")
            || User.IsInRole("Celestial")
            || User.IsInRole("Administrator"));
        var queueScope = allServicesRequested
            ? LogistikMedisApprovalQueueScope.AllServices
            : LogistikMedisApprovalQueueScope.Scoped;

        var query = new LogistikMedisApprovalQueueQuery(
            tglYmd1,
            tglYmd2,
            layananOrderIds,
            queueScope,
            allServicesAuthorized);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpPost("order-mutasi/approve-with-adjustments")]
    public async Task<IActionResult> ApproveOrderMutasiWithAdjustments([FromBody] LogistikMedisOrderMutasiApproveCommand cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpGet("order-mutasi/{layananOrderId}/{tglYmd1}/{tglYmd2}")]
    public async Task<IActionResult> ListOrderMutasi(string layananOrderId, string tglYmd1, string tglYmd2)
    {
        var query = new LogistikMedisOrderMutasiListQuery(layananOrderId, tglYmd1, tglYmd2);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpPost("order-mutasi/submit-batch")]
    public async Task<IActionResult> SubmitOrderMutasiBatch([FromBody] LogistikMedisOrderMutasiSubmitBatchCommand cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }

    [HttpGet("mutasi-masuk/{layananTujuanId}/{tglYmd1}/{tglYmd2}")]
    public async Task<IActionResult> ListMutasiMasuk(string layananTujuanId, string tglYmd1, string tglYmd2)
    {
        var query = new LogistikMedisMutasiMasukQuery(layananTujuanId, tglYmd1, tglYmd2);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpGet("mutasi-keluar/{layananAsalId}/{tglYmd1}/{tglYmd2}")]
    public async Task<IActionResult> ListMutasiKeluar(string layananAsalId, string tglYmd1, string tglYmd2)
    {
        var query = new LogistikMedisMutasiKeluarListQuery(layananAsalId, tglYmd1, tglYmd2);
        var response = await _mediator.Send(query);
        return Ok(new JSendOk(response));
    }

    [HttpPost("mutasi-keluar/dispatch-batch")]
    public async Task<IActionResult> DispatchMutasiKeluarBatch([FromBody] LogistikMedisMutasiKeluarDispatchBatchCommand cmd)
    {
        var response = await _mediator.Send(cmd);
        return Ok(new JSendOk(response));
    }
}
