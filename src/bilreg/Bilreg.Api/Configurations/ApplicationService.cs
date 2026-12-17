using Bilreg.Api.SignalR;
using Bilreg.Application;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.AdmisiRanapContext;
using Bilreg.Application.AdmisiRanapContext.AdmissionFeature;
using Bilreg.Application.AdmisiRanapContext.AdmissionFeature.UseCases;
using Bilreg.Application.BrgContext.PricingPolicyFeature;
using Bilreg.Application.BedUsageContext.WardCockpitFeature;
using Bilreg.Application.ChargeContext.TindakanFeature;
using Bilreg.Application.InventoryContext.PakaiBrgFeature;
using Bilreg.Application.LabContext.LabOrderFeature;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.IgdContext;
using Bilreg.Application.IgdContext.IgdVisitFeature;
using Bilreg.Application.IgdContext.IgdVisitFeature.TriageEngine;
using Bilreg.Application.IgdContext.TindakanIgdFeature;
using Bilreg.Application.PaymentContext.PasienBalanceFeature;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Nuna.Lib.AutoNumberHelper;
using Nuna.Lib.CleanArchHelper;
using Scrutor;

namespace Bilreg.Api.Configurations;

public static class ApplicationService
{
    private const string APPLICATION_ASSEMBLY = "Bilreg.Application";

    public static IServiceCollection AddApplication(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblies(
                typeof(ApplicationAssemblyAnchor).Assembly));

        services
            .AddScoped<INunaCounterBL, NunaCounterBL>()
            .AddScoped<ITriageMethodEngine, AtsTriageEngine>()
            .AddScoped<ITriageMethodEngineResolver, TriageMethodEngineResolver>()
            .AddScoped<ITriageEvaluationService, TriageEvaluationService>()
            .AddScoped<IAddBillAppService, AddBillAppService>()
            .AddScoped<IAdmissionCurrentLocationResolver, AdmissionCurrentLocationResolver>()
            .AddScoped<IAdmissionRegistrationOrchestrator, AdmissionRegistrationOrchestrator>()
            .AddScoped<IPasienTrackerInpatientCoordinator, PasienTrackerInpatientCoordinator>()
            .AddScoped<PasienBalanceBootstrapService>()
            .AddScoped<IPasienBalanceLoader, PasienBalanceLoader>()
            .AddScoped<IJourneyCandidateFinder, JourneyCandidateFinder>()
            .AddScoped<IBrgPricingService, BrgPricingService>()
            .AddScoped<IPakaiBrgInternalService, PakaiBrgInternalService>()
            .AddScoped<ITindakanBomProcessor, TindakanBomProcessor>()
            .AddScoped<IEmrOrderTdkAutoGenerateService, EmrOrderTdkAutoGenerateService>()
            .AddScoped<ITindakanEmrLabelPayloadBuilder, TindakanEmrLabelPayloadBuilder>()
            .AddScoped<ITindakanIgdEmrLabelPayloadBuilder, TindakanIgdEmrLabelPayloadBuilder>()
            .AddScoped<ILabOrderEmrLabelPayloadBuilder, LabOrderEmrLabelPayloadBuilder>()
            .AddScoped<IEmrLabelDeliveredHandler, TindakanEmrLabelDeliveredHandler>()
            .AddScoped<IEmrLabelDeliveredHandler, TindakanIgdEmrLabelDeliveredHandler>()
            .AddScoped<IEmrLabelDeliveredHandler, LabEmrLabelDeliveredHandler>()
            .AddScoped<IEmrLabelDeliveredHandler, LabOrderChargeEmrLabelDeliveredHandler>()
            .AddScoped<ILabOrderBomProcessor, LabOrderBomProcessor>()
            .AddScoped<IIgdBillingPostingOrchestrator, IgdBillingPostingOrchestrator>()
            .AddScoped<IIgdStockService, IgdStockService>()
            .AddScoped<IJurnalRoService, JurnalRoService>();
        
        services.AddScoped<IAdmissionQueueRefreshPublisher>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AdmissionQueueApiOptions>>().Value;
            if (!options.SignalRRefreshEnabled)
                return new NullAdmissionQueueRefreshPublisher();
            return ActivatorUtilities.CreateInstance<SignalRAdmissionQueueRefreshPublisher>(sp);
        });
        services.AddScoped<IClinicQueueRefreshPublisher>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AdmissionQueueApiOptions>>().Value;
            if (!options.SignalRRefreshEnabled)
                return new NullClinicQueueRefreshPublisher();
            return ActivatorUtilities.CreateInstance<SignalRClinicQueueRefreshPublisher>(sp);
        });
        services.AddScoped<ITindakanTimelineRefreshPublisher>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AdmissionQueueApiOptions>>().Value;
            if (!options.SignalRRefreshEnabled)
                return new NullTindakanTimelineRefreshPublisher();
            return ActivatorUtilities.CreateInstance<SignalRTindakanTimelineRefreshPublisher>(sp);
        });

        services.TryAddScoped<IWardCockpitEventPublisher, NullWardCockpitEventPublisher>();
        
        services
            .Scan(selector => selector
                .FromAssemblyOf<ApplicationAssemblyAnchor>()
                    .AddClasses(c => c.AssignableTo(typeof(INunaWriter<>)))
                    .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                    .AsSelfWithInterfaces()
                    .WithScopedLifetime()
                .FromAssemblyOf<ApplicationAssemblyAnchor>()
                    .AddClasses(c => c.AssignableTo(typeof(INunaWriterWithReturn<>)))
                    .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                    .AsSelfWithInterfaces()
                    .WithScopedLifetime() 
                .FromAssemblyOf<ApplicationAssemblyAnchor>()
                    .AddClasses(c => c.AssignableTo(typeof(INunaBuilder<>)))
                    .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                    .AsSelfWithInterfaces()
                    .WithScopedLifetime()
                .FromAssemblyOf<ApplicationAssemblyAnchor>()
                    .AddClasses(c => c.AssignableTo(typeof(INunaService<,>)))
                    .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                    .AsSelfWithInterfaces()
                    .WithScopedLifetime()
                .FromAssemblyOf<ApplicationAssemblyAnchor>()
                    .AddClasses(c => c.AssignableTo(typeof(IFactoryLoadOrNull<,>)))
                    .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                    .AsSelfWithInterfaces()
                    .WithScopedLifetime()                 
                .FromAssemblyOf<ApplicationAssemblyAnchor>()
                    .AddClasses(c => c.AssignableTo(typeof(IFactoryLoad<,>)))
                    .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                    .AsSelfWithInterfaces()
                    .WithScopedLifetime()                 
            );
        return services;
    }
}
