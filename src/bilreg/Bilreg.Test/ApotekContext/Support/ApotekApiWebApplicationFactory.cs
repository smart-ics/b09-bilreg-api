using Bilreg.Api.Authorization;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.ApotekContext.CopyResepFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.SalesOrderFeature;
using Bilreg.Application.ApotekContext.StockPlanningFeature;
using Bilreg.Application.ApotekContext.TelaahResepFeature;
using Bilreg.Application.SalesContext.ResepFeature;
using Bilreg.Application.Shared;
using Bilreg.Test.ApotekContext.PenjualanFeature;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bilreg.Test.ApotekContext.Support;

public sealed class ApotekApiTestHarness
{
    public InMemoryResepRepo ResepRepo { get; } = new();
    public FakeResepDal ResepDal { get; } = new();
    public InMemoryTelaahRepo TelaahRepo { get; } = new();
    public InMemorySalesOrderRepo SalesOrderRepo { get; } = new();
    public InMemoryCopyResepRepo CopyResepRepo { get; } = new();
    public IAvailableStockPort AvailableStockPort { get; set; } = new FailClosedAvailableStockPort();
    public IKemkesKajianResepCatalogPort KemkesKajianCatalogPort { get; set; } = new FakeKemkesKajianResepCatalogPort();
    public InMemoryPenjualanRepo PenjualanRepo { get; } = new();
    public FakeRegRepo RegRepo { get; } = new();
    public FakeTrkTarifPricingPort PricingPort { get; } = new();
    public FakeTrkBillingChargePort BillingChargePort { get; } = new();
    public FakeTataRekeningPermissionPort TataRekeningPermissionPort { get; } = new();
    public FakeRegistrasiStatusPort RegistrasiStatusPort { get; } = new();
    public FakeFornasCheckPort FornasCheckPort { get; } = new();
    public InMemoryQueueMappingRepo QueueMappingRepo { get; } = new();
    public InMemoryBrgRepo BrgRepo { get; } = new();
    public InMemoryPakaiBrgRepo PakaiBrgRepo { get; } = new();

    public void Reset()
    {
        ResepRepo.Store.Clear();
        ResepDal.LockedPrescriptions.Clear();
        TelaahRepo.Store.Clear();
        TelaahRepo.KajianStore.Clear();
        SalesOrderRepo.Store.Clear();
        CopyResepRepo.Store.Clear();
        QueueMappingRepo.Store.Clear();
        BrgRepo.Store.Clear();
        PakaiBrgRepo.StokByLayanan.Clear();
        AvailableStockPort = new FailClosedAvailableStockPort();
        KemkesKajianCatalogPort = new FakeKemkesKajianResepCatalogPort();
        PenjualanRepo.Store.Clear();
        RegRepo.Store.Clear();
        PricingPort.CustomPrices.Clear();
        BillingChargePort.ChargedRequests.Clear();
        BillingChargePort.CancelledCharges.Clear();
        TataRekeningPermissionPort.AllowModificationResult = true;
        TataRekeningPermissionPort.AllowVoidResult = true;
        RegistrasiStatusPort.ClosedRegIds.Clear();
        RegistrasiStatusPort.DefaultIsRegKeluar = false;
        FornasCheckPort.NonFornasItemIds.Clear();
    }

    public void ConfigureServices(IServiceCollection services)
    {
        services.RemoveAll<IResepRepo>();
        services.AddScoped<IResepRepo>(_ => ResepRepo);

        services.RemoveAll<Bilreg.Application.SalesContext.ResepFeature.IResepDal>();
        services.AddScoped<Bilreg.Application.SalesContext.ResepFeature.IResepDal>(_ => ResepDal);

        services.RemoveAll<ITelaahResepRepo>();
        services.AddScoped<ITelaahResepRepo>(_ => TelaahRepo);

        services.RemoveAll<ISalesOrderRepo>();
        services.AddScoped<ISalesOrderRepo>(_ => SalesOrderRepo);

        services.RemoveAll<ICopyResepRepo>();
        services.AddScoped<ICopyResepRepo>(_ => CopyResepRepo);

        services.RemoveAll<IAvailableStockPort>();
        services.AddScoped<IAvailableStockPort>(_ => AvailableStockPort);

        services.RemoveAll<IKemkesKajianResepCatalogPort>();
        services.AddScoped<IKemkesKajianResepCatalogPort>(_ => KemkesKajianCatalogPort);

        services.RemoveAll<IPenjualanRepo>();
        services.AddScoped<IPenjualanRepo>(_ => PenjualanRepo);

        services.RemoveAll<IRegRepo>();
        services.AddScoped<IRegRepo>(_ => RegRepo);

        services.RemoveAll<ITrkTarifPricingPort>();
        services.AddScoped<ITrkTarifPricingPort>(_ => PricingPort);

        services.RemoveAll<ITrkBillingChargePort>();
        services.AddScoped<ITrkBillingChargePort>(_ => BillingChargePort);

        services.RemoveAll<ITataRekeningInvoicePermissionPort>();
        services.AddScoped<ITataRekeningInvoicePermissionPort>(_ => TataRekeningPermissionPort);

        services.RemoveAll<IRegistrasiStatusPort>();
        services.AddScoped<IRegistrasiStatusPort>(_ => RegistrasiStatusPort);

        services.RemoveAll<IFornasCheckPort>();
        services.AddScoped<IFornasCheckPort>(_ => FornasCheckPort);

        services.RemoveAll<IPharmacyQueueMappingRepo>();
        services.AddScoped<IPharmacyQueueMappingRepo>(_ => QueueMappingRepo);

        services.RemoveAll<IQueueMappingRepo>();
        services.AddScoped<IQueueMappingRepo>(_ => QueueMappingRepo);

        services.RemoveAll<Bilreg.Application.BrgContext.BrgFeature.IBrgRepo>();
        services.AddScoped<Bilreg.Application.BrgContext.BrgFeature.IBrgRepo>(_ => BrgRepo);

        services.RemoveAll<Bilreg.Application.InventoryContext.PakaiBrgFeature.IPakaiBrgRepo>();
        services.AddScoped<Bilreg.Application.InventoryContext.PakaiBrgFeature.IPakaiBrgRepo>(_ => PakaiBrgRepo);

        // Keep the REAL claims-based user context so the actor id stamped by
        // AptActor.Require comes from the authenticated principal, not a test double.
        services.RemoveAll<ICurrentUserContext>();
        services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();
    }
}

public sealed class ApotekApiWebApplicationFactory : WebApplicationFactory<Program>
{
    public ApotekApiTestHarness Harness { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.PostConfigureAll<AuthenticationOptions>(options =>
            {
                options.DefaultAuthenticateScheme = ApotekApiTestAuthHandler.AuthScheme;
                options.DefaultChallengeScheme = ApotekApiTestAuthHandler.AuthScheme;
                options.DefaultForbidScheme = ApotekApiTestAuthHandler.AuthScheme;
            });

            services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, ApotekApiTestAuthHandler>(ApotekApiTestAuthHandler.AuthScheme, _ => { });

            Harness.ConfigureServices(services);
        });
    }

    public HttpClient CreateAuthenticatedClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(ApotekApiTestAuthHandler.AuthScheme);
        return client;
    }

    public HttpClient CreateUnauthenticatedClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
}
