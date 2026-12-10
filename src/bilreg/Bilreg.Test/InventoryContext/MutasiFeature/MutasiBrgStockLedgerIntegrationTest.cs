using System.Data.SqlClient;
using Bilreg.Api.Configurations;
using Bilreg.Application.InventoryContext.MutasiFeature;
using Bilreg.Application.InventoryContext.MutasiFeature.UseCases;
using Bilreg.Application.InventoryContext.StockLedgerFeature.Ports;
using Bilreg.Application.InventoryContext.StockLedgerFeature.UseCases;
using Bilreg.Application.Shared.AuditLogFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.BrgContext.BrgFeature;
using Bilreg.Domain.InventoryContext;
using Bilreg.Domain.InventoryContext.MutasiFeature;
using Bilreg.Domain.InventoryContext.StockLedgerFeature;
using Bilreg.Domain.Shared.AuditLogFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure;
using Bilreg.Infrastructure.InventoryContext.StockLedgerFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Bilreg.Test.InventoryContext.StockLedgerFeature;
using Dapper;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Nuna.Lib.AutoNumberHelper;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Test.InventoryContext.MutasiFeature;

[Collection(StockLedgerSqlCollection.Name)]
public class MutasiBrgStockLedgerIntegrationTest
{
    private const string SrcLayananId = "LY001";
    private const string DstLayananId = "LY002";
    private const string UserId = "tester";

    private static (ServiceProvider Provider, IOptions<DatabaseOptions> DbOpt) BuildServiceProvider()
    {
        var dbOpt = ConnStringHelper.GetTestEnv();
        var connStr = ConnStringHelper.Get(dbOpt.Value);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = connStr,
                ["BusinessDate:DateFormat"] = "yyyy-MM-dd"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSignalR();
        services.AddApplication(config);
        services.AddInfrastructure(config);
        services.AddSingleton(dbOpt);
        services.AddSingleton<IAuditRepo, InMemoryAuditRepo>();
        services.AddSingleton<ITglJamProvider>(new FixedTglJamProvider(new DateTime(2026, 6, 15, 10, 30, 0)));

        return (services.BuildServiceProvider(), dbOpt);
    }

    [Fact]
    public async Task DispatchAndCancel_FefoMultiBatch_ShouldTransferAndRestoreViaStockLedgerWithoutBilrgStokAccess()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();
        var (provider, dbOpt) = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var brgId = $"TM{Guid.NewGuid():N}"[..10];
        var writer = new LegacyStockWriterPort(dbOpt);
        var readPort = sp.GetRequiredService<ILegacyStockReadPort>();
        var mutasiRepo = sp.GetRequiredService<IMutasiBrgRepo>();
        var mediator = sp.GetRequiredService<IMediator>();

        writer.InsertInbound(new LegacyInboundWriteRequest(
            brgId, "DOINT001", SrcLayananId, 5m, 100m,
            new DateTime(2027, 2, 1), new DateTime(2026, 6, 1), new DateTime(2026, 6, 1),
            "DOINT001", "DO", NoBatch: "BATCH-A", SatuanId: "TAB"));
        Thread.Sleep(15);
        writer.InsertInbound(new LegacyInboundWriteRequest(
            brgId, "DOINT002", SrcLayananId, 10m, 120m,
            new DateTime(2027, 2, 1), new DateTime(2026, 6, 2), new DateTime(2026, 6, 2),
            "DOINT002", "DO", NoBatch: "BATCH-A", SatuanId: "TAB"));

        var mutasiId = NunaId.NewLegacy("MT", 'I');
        var mutasi = MutasiBrgModel.Create(
            mutasiId,
            new DateTime(2026, 6, 15, 9, 0, 0),
            new LayananReff(SrcLayananId, "Asal"),
            new LayananReff(DstLayananId, "Tujuan"),
            userId: UserId);
        mutasi.AddItem(MutasiBrgItemModel.Create(
            1, new BrgReff(brgId, "Obat FEFO"), "BATCH-A", "2027-02-01", 8m, new SatuanType("TAB", "Tablet")));
        mutasiRepo.SaveChanges(mutasi);

        // Act 1: Dispatch
        await mediator.Send(new MutasiBrgDispatchCommand(mutasiId, UserId));

        var srcAfterDispatch = readPort.ListBalancesAtLocation(brgId, SrcLayananId);
        srcAfterDispatch.Sum(x => x.QtySisa).Should().Be(7m);
        srcAfterDispatch.Should().ContainSingle(x => x.BrgMasukReffId == "DOINT002" && x.QtySisa == 7m);

        var transitAfterDispatch = readPort.ListBalancesAtLocation(brgId, InventoryLocationIds.LogisticsTransitLayananId);
        transitAfterDispatch.Sum(x => x.QtySisa).Should().Be(8m);

        readPort.ListJournalsBySource(mutasiId, brgId, SrcLayananId, "MT_OUT").Sum(x => x.QtyOut).Should().Be(8m);
        readPort.ListJournalsBySource(mutasiId, brgId, InventoryLocationIds.LogisticsTransitLayananId, "MT_IN").Sum(x => x.QtyIn).Should().Be(8m);

        AssertZeroBilrgStokRows(dbOpt, brgId);

        // Act 2: Cancel
        await mediator.Send(new MutasiBrgCancelCommand(mutasiId, UserId, "Batal uji FEFO"));

        var srcAfterCancel = readPort.ListBalancesAtLocation(brgId, SrcLayananId);
        srcAfterCancel.Sum(x => x.QtySisa).Should().Be(15m);
        srcAfterCancel.Should().Contain(x => x.BrgMasukReffId == "DOINT001" && x.QtySisa == 5m);
        srcAfterCancel.Should().Contain(x => x.BrgMasukReffId == "DOINT002" && x.QtySisa == 10m);

        readPort.ListBalancesAtLocation(brgId, InventoryLocationIds.LogisticsTransitLayananId)
            .Sum(x => x.QtySisa).Should().Be(0m);

        readPort.ListJournalsBySource(mutasiId, brgId, InventoryLocationIds.LogisticsTransitLayananId, "MT_IN_V")
            .Sum(x => x.QtyOut).Should().Be(8m);
        readPort.ListJournalsBySource(mutasiId, brgId, SrcLayananId, "MT_OUT_V")
            .Sum(x => x.QtyIn).Should().Be(8m);

        var cancelled = mutasiRepo.LoadEntity(mutasi).Value;
        cancelled.State.Should().Be(MutasiBrgStateEnum.Cancelled);

        AssertZeroBilrgStokRows(dbOpt, brgId);
    }

    [Fact]
    public async Task DispatchAndCancel_NonBatchWithoutEdSentinel3000_ShouldMatchOnlyNoEdLot()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        using var trans = TransHelper.NewScope();
        var (provider, dbOpt) = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var brgId = $"TM{Guid.NewGuid():N}"[..10];
        var writer = new LegacyStockWriterPort(dbOpt);
        var readPort = sp.GetRequiredService<ILegacyStockReadPort>();
        var mutasiRepo = sp.GetRequiredService<IMutasiBrgRepo>();
        var mediator = sp.GetRequiredService<IMediator>();

        // Lot 1: non-batch, no-ED (3000-01-01)
        writer.InsertInbound(new LegacyInboundWriteRequest(
            brgId, "DOINT003", SrcLayananId, 12m, 50m,
            StockLedgerSentinel.EmptyDate, new DateTime(2026, 6, 1), new DateTime(2026, 6, 1),
            "DOINT003", "DO", NoBatch: string.Empty, SatuanId: "PCS"));
        Thread.Sleep(15);
        // Lot 2: non-batch, dated ED (should NOT be touched)
        writer.InsertInbound(new LegacyInboundWriteRequest(
            brgId, "DOINT004", SrcLayananId, 9m, 55m,
            new DateTime(2027, 8, 1), new DateTime(2026, 6, 2), new DateTime(2026, 6, 2),
            "DOINT004", "DO", NoBatch: string.Empty, SatuanId: "PCS"));

        var mutasiId = NunaId.NewLegacy("MT", 'N');
        var mutasi = MutasiBrgModel.Create(
            mutasiId,
            new DateTime(2026, 6, 15, 9, 0, 0),
            new LayananReff(SrcLayananId, "Asal"),
            new LayananReff(DstLayananId, "Tujuan"),
            userId: UserId);
        mutasi.AddItem(MutasiBrgItemModel.Create(
            1, new BrgReff(brgId, "Alkes Non-ED"), string.Empty, "3000-01-01", 4m, new SatuanType("PCS", "Pieces")));
        mutasiRepo.SaveChanges(mutasi);

        await mediator.Send(new MutasiBrgDispatchCommand(mutasiId, UserId));

        var srcAfterDispatch = readPort.ListBalancesAtLocation(brgId, SrcLayananId);
        srcAfterDispatch.Should().Contain(x => x.TglEd == StockLedgerSentinel.EmptyDate && x.QtySisa == 8m);
        srcAfterDispatch.Should().Contain(x => x.TglEd == new DateTime(2027, 8, 1) && x.QtySisa == 9m);

        var transitAfterDispatch = readPort.ListBalancesAtLocation(brgId, InventoryLocationIds.LogisticsTransitLayananId);
        transitAfterDispatch.Should().ContainSingle(x => x.TglEd == StockLedgerSentinel.EmptyDate && x.QtySisa == 4m);

        await mediator.Send(new MutasiBrgCancelCommand(mutasiId, UserId, "Batal uji non-ED"));

        var srcAfterCancel = readPort.ListBalancesAtLocation(brgId, SrcLayananId);
        srcAfterCancel.Should().Contain(x => x.TglEd == StockLedgerSentinel.EmptyDate && x.QtySisa == 12m);
        srcAfterCancel.Should().Contain(x => x.TglEd == new DateTime(2027, 8, 1) && x.QtySisa == 9m);
        AssertZeroBilrgStokRows(dbOpt, brgId);
    }

    [Fact]
    public async Task Cancel_WithoutPriorTbBukuEvidence_ShouldFailClosedAndNotRestoreStock()
    {
        StockLedgerV2SchemaFixture.EnsureSchema();
        var (provider, dbOpt) = BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var brgId = $"TM{Guid.NewGuid():N}"[..10];
        var readPort = sp.GetRequiredService<ILegacyStockReadPort>();
        var mutasiRepo = sp.GetRequiredService<IMutasiBrgRepo>();
        var mediator = sp.GetRequiredService<IMediator>();

        var mutasiId = NunaId.NewLegacy("MT", 'F');
        var mutasi = MutasiBrgModel.Create(
            mutasiId,
            new DateTime(2026, 6, 15, 9, 0, 0),
            new LayananReff(SrcLayananId, "Asal"),
            new LayananReff(DstLayananId, "Tujuan"),
            userId: UserId);
        mutasi.AddItem(MutasiBrgItemModel.Create(
            1, new BrgReff(brgId, "Barang Tanpa Bukti"), "B-GHOST", "2027-12-31", 5m, new SatuanType("TAB", "Tablet")));
        mutasi.Dispatch(UserId, new DateTime(2026, 6, 15, 9, 5, 0));
        mutasiRepo.SaveChanges(mutasi);

        try
        {
            var act = async () => await mediator.Send(new MutasiBrgCancelCommand(mutasiId, UserId, "Batal tanpa buku"));
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*OriginalNotFound*");

            readPort.ListBalancesAtLocation(brgId, SrcLayananId).Should().BeEmpty();
            readPort.ListBalancesAtLocation(brgId, InventoryLocationIds.LogisticsTransitLayananId).Should().BeEmpty();
            mutasiRepo.LoadEntity(mutasi).Value.State.Should().Be(MutasiBrgStateEnum.Dispatched);
            AssertZeroBilrgStokRows(dbOpt, brgId);
        }
        finally
        {
            mutasiRepo.DeleteEntity(mutasi);
        }
    }

    private static void AssertZeroBilrgStokRows(IOptions<DatabaseOptions> dbOpt, string brgId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(dbOpt.Value));
        conn.Open();
        const string sql = """
            SELECT
                (SELECT COUNT(1) FROM BILRG_StokBatch WHERE BrgId = @BrgId) +
                (SELECT COUNT(1) FROM BILRG_StokLokasi WHERE BrgId = @BrgId)
            """;
        var count = conn.ExecuteScalar<int>(sql, new { BrgId = brgId });
        count.Should().Be(0, "MutasiBrg must not write to BILRG_Stok* tables");
    }

    private sealed class InMemoryAuditRepo : IAuditRepo
    {
        public void SaveChanges(AuditLog model) { }
    }

    private sealed class FixedTglJamProvider(DateTime now) : ITglJamProvider
    {
        public DateTime Now => now;
    }
}
