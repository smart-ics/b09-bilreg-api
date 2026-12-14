using System.Net;
using System.Text.Json;
using Bilreg.Api.Configurations;
using Bilreg.Application.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class KmoTargetContractsTest
{
    [Fact]
    public void TargetContracts_ExposeRequiredLifecycleAndContextFields()
    {
        var context = new KmoCommandContext(
            "actor-1", "idem-1", 4,
            new KmoAuditContext("PelaksanaanOperasi", "operational update", "corr-1"));
        var command = new KmoMaterialFinalizeCommand("OP-1", context with
        {
            StateGuard = new KmoStateGuard(
                new[] { KmoOperationState.OpStarted, KmoOperationState.RecoveryStarted },
                KmoOperationState.OpStarted)
        });

        command.OrderOpId.Should().Be("OP-1");
        command.Context.ActorId.Should().Be("actor-1");
        command.Context.IdempotencyKey.Should().Be("idem-1");
        command.Context.AggregateVersion.Should().Be(4);
        command.Context.Audit.CorrelationId.Should().Be("corr-1");
        command.Context.StateGuard!.AllowedStates.Should().Contain(KmoOperationState.OpStarted);
        command.Context.StateGuard.ExpectedState.Should().Be(KmoOperationState.OpStarted);
    }

    [Fact]
    public void QueryContracts_ExposeAllTargetReadRouteBoundaries()
    {
        var tariff = new KmoTariffCatalogRequest("lap", "PROC-1");
        var conflict = new KmoRoomConflictRequest("ROOM-1", DateTime.UtcNow, DateTime.UtcNow.AddHours(1));
        var material = new KmoMaterialCatalogRequest("implant", "IMPLANT", "LOC-1", true);
        var locations = new KmoStockLocationsRequest("OK");
        var availability = new KmoStockAvailabilityRequest("BRG-1", "LOC-1");

        tariff.Keyword.Should().Be("lap");
        conflict.RoomId.Should().Be("ROOM-1");
        material.IncludeZeroStock.Should().BeTrue();
        locations.RoomCategory.Should().Be("OK");
        availability.BrgId.Should().Be("BRG-1");
    }

    [Fact]
    public void ErrorCodes_ContainArchitectureRequiredCodes()
    {
        new[]
        {
            KmoErrorCodes.RoomOccupied,
            KmoErrorCodes.SafetyChecklistIncomplete,
            KmoErrorCodes.MaterialNotFinalized,
            KmoErrorCodes.MaterialInsufficientStock,
            KmoErrorCodes.ImplantTraceabilityIncomplete
        }.Should().OnlyContain(code => code.StartsWith("KMO_"));
    }

    [Fact]
    public async Task Middleware_SerializesTargetBusinessErrorEnvelopeAndStatus()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/Operation/Material/Finalize";
        context.Response.Body = new MemoryStream();
        RequestDelegate next = _ => throw new KmoBusinessException(
            KmoErrorCodes.MaterialInsufficientStock,
            "Saldo stok tidak mencukupi.",
            (int)HttpStatusCode.UnprocessableEntity,
            new { lineId = "LINE-1" });

        await new ErrorHandlerMiddleware(next, NullLogger<ErrorHandlerMiddleware>.Instance).Invoke(context);

        context.Response.StatusCode.Should().Be(422);
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        var root = document.RootElement;
        root.GetProperty("status").GetString().Should().Be("fail");
        root.GetProperty("code").GetString().Should().Be(KmoErrorCodes.MaterialInsufficientStock);
        root.GetProperty("message").GetString().Should().Be("Saldo stok tidak mencukupi.");
        root.GetProperty("data").GetProperty("lineId").GetString().Should().Be("LINE-1");
    }
}
