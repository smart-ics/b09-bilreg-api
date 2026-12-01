using System.Text.Json;
using Bilreg.Api.Configurations;
using Bilreg.Application.BrmContext.BrmMasterFeature;
using Bilreg.Application.BrmContext.Diagnosis9CmFeature;
using Bilreg.Application.BrmContext.DiagnosisSnomedFeature;
using Bilreg.Application.BrmContext.MorbiditasFeature;
using Bilreg.Application.BrmContext.RencanaKontrolFeature;
using Bilreg.Infrastructure.BrmContext.BrmMasterFeature;
using Bilreg.Infrastructure.BrmContext.Diagnosis9CmFeature;
using Bilreg.Infrastructure.BrmContext.DiagnosisSnomedFeature;
using Bilreg.Infrastructure.BrmContext.MorbiditasFeature;
using Bilreg.Infrastructure.BrmContext.RencanaKontrolFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bilreg.Test.BrmContext;

public class BrmContextDiRegistrationTest
{
    private static IConfiguration BuildConfiguration(string baseApiUrl = "http://localhost:5055")
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Emr:BaseApiUrl"] = baseApiUrl
            })
            .Build();

    [Fact]
    public void AddInfrastructure_RegistersAllBrmContextGatewaysAndOptionsAsScoped()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(BuildConfiguration("http://emr25.local:5055"));

        AssertScopedRegistration<IBrmMasterEmrGateway, BrmMasterEmrGateway>(services);
        AssertScopedRegistration<IDiagnosis9CmEmrGateway, Diagnosis9CmEmrGateway>(services);
        AssertScopedRegistration<IDiagnosisSnomedEmrGateway, DiagnosisSnomedEmrGateway>(services);
        AssertScopedRegistration<IMorbiditasEmrGateway, MorbiditasEmrGateway>(services);
        AssertScopedRegistration<IRencanaKontrolEmrGateway, RencanaKontrolEmrGateway>(services);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var options = scope.ServiceProvider.GetRequiredService<IOptions<EmrOptions>>();
        options.Value.BaseApiUrl.Should().Be("http://emr25.local:5055");

        scope.ServiceProvider.GetRequiredService<IRestClientFactory>().Should().BeOfType<RestClientFactory>();
        scope.ServiceProvider.GetRequiredService<IBrmMasterEmrGateway>().Should().BeOfType<BrmMasterEmrGateway>();
        scope.ServiceProvider.GetRequiredService<IDiagnosis9CmEmrGateway>().Should().BeOfType<Diagnosis9CmEmrGateway>();
        scope.ServiceProvider.GetRequiredService<IDiagnosisSnomedEmrGateway>().Should().BeOfType<DiagnosisSnomedEmrGateway>();
        scope.ServiceProvider.GetRequiredService<IMorbiditasEmrGateway>().Should().BeOfType<MorbiditasEmrGateway>();
        scope.ServiceProvider.GetRequiredService<IRencanaKontrolEmrGateway>().Should().BeOfType<RencanaKontrolEmrGateway>();
    }

    [Fact]
    public void AddApplicationAndInfrastructure_ResolvesMediatorAndAllBrmContextHandlers()
    {
        var config = BuildConfiguration();
        var services = new ServiceCollection();
        services.AddApplication(config);
        services.AddInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IMediator>().Should().NotBeNull();

        // BrmMasterFeature handlers
        sp.GetRequiredService<IRequestHandler<BrmSearchIcd10Query, BrmGatewayResult<IEnumerable<BrmIcd10Dto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmGetIcd10Query, BrmGatewayResult<BrmIcd10Dto>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmSearchIcd9CmQuery, BrmGatewayResult<IEnumerable<BrmIcd9CmDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmGetIcd9CmQuery, BrmGatewayResult<BrmIcd9CmDto>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmListKeadaanKeluarDkQuery, BrmGatewayResult<IEnumerable<BrmKeadaanKeluarDkDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmListCaraKeluarDkQuery, BrmGatewayResult<IEnumerable<BrmCaraKeluarDkDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmListTempatLahirDkQuery, BrmGatewayResult<IEnumerable<BrmTempatLahirDkDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmListSebabMatiQuery, BrmGatewayResult<IEnumerable<BrmSebabMatiDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmListIcdDetailSiteQuery, BrmGatewayResult<IEnumerable<BrmIcdDetailSiteDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<BrmListIcdDetailNeoplasmaQuery, BrmGatewayResult<IEnumerable<BrmIcdDetailNeoplasmaDto>>>>()
            .Should().BeOfType<BrmMasterQueryHandlers>();

        // Diagnosis9CmFeature handlers
        sp.GetRequiredService<IRequestHandler<ListDiagnosis9CmQuery, BrmGatewayResult<IEnumerable<BrmDiagnosis9CmItemDto>>>>()
            .Should().BeOfType<ListDiagnosis9CmQueryHandler>();
        sp.GetRequiredService<IRequestHandler<AddDiagnosis9CmCommand, BrmGatewayResult<BrmAddDiagnosis9CmResultDto>>>()
            .Should().BeOfType<Diagnosis9CmCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<RemoveDiagnosis9CmCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<Diagnosis9CmCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<DeleteRegDiagnosis9CmCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<Diagnosis9CmCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<Diagnosis9CmSetUrutCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<Diagnosis9CmCommandHandlers>();

        // DiagnosisSnomedFeature handlers
        sp.GetRequiredService<IRequestHandler<ListSnomedProcedureQuery, BrmGatewayResult<IEnumerable<BrmSnomedProcedureItemDto>>>>()
            .Should().BeOfType<ListSnomedProcedureQueryHandler>();
        sp.GetRequiredService<IRequestHandler<AddSnomedProcedureCommand, BrmGatewayResult<JsonElement?>>>()
            .Should().BeOfType<DiagnosisSnomedCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<RemoveSnomedProcedureCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<DiagnosisSnomedCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<SnomedProcedureSetUrutCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<DiagnosisSnomedCommandHandlers>();

        // MorbiditasFeature handlers
        sp.GetRequiredService<IRequestHandler<GetMorbiditasByRegIdQuery, BrmGatewayResult<BrmMorbiditasGetDto>>>()
            .Should().BeOfType<MorbiditasQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<ListMorbiditasPasienQuery, BrmGatewayResult<IEnumerable<BrmMorbiditasPasienListItemDto>>>>()
            .Should().BeOfType<MorbiditasQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<ListMorbiditasByPeriodeQuery, BrmGatewayResult<IEnumerable<BrmMorbiditasListItemDto>>>>()
            .Should().BeOfType<MorbiditasQueryHandlers>();
        sp.GetRequiredService<IRequestHandler<CreateMorbiditasCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<MorbiditasCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<AddMorbiditasDischargeCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<MorbiditasCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<AddMorbiditasDiagRegulerCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<MorbiditasCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<SetMorbiditasDiagUrutCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<MorbiditasCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<VerifyMorbiditasCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<MorbiditasCommandHandlers>();
        sp.GetRequiredService<IRequestHandler<UnlockMorbiditasCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<MorbiditasCommandHandlers>();

        // RencanaKontrolFeature handlers
        sp.GetRequiredService<IRequestHandler<ListRencanaKontrolQuery, BrmGatewayResult<IEnumerable<BrmRencanaKontrolItemDto>>>>()
            .Should().BeOfType<ListRencanaKontrolQueryHandler>();
        sp.GetRequiredService<IRequestHandler<PatchRencanaKontrolEocCommand, BrmGatewayResult<string>>>()
            .Should().BeOfType<RencanaKontrolCommandHandlers>();
    }

    private static void AssertScopedRegistration<TInterface, TImpl>(IServiceCollection services)
    {
        var descriptor = services.FirstOrDefault(s => s.ServiceType == typeof(TInterface));
        descriptor.Should().NotBeNull();
        descriptor!.ImplementationType.Should().Be(typeof(TImpl));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }
}
