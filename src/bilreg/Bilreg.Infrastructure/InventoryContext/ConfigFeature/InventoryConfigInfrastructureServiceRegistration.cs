using Bilreg.Application.InventoryContext.ConfigFeature;
using Microsoft.Extensions.DependencyInjection;

namespace Bilreg.Infrastructure.InventoryContext.ConfigFeature;

public static class InventoryConfigInfrastructureServiceRegistration
{
    public static IServiceCollection AddInventoryConfigFeature(this IServiceCollection services)
    {
        services.AddScoped<IGudangFarConfigDal, GudangFarConfigDal>();
        services.AddScoped<IGudangFarConfigRepo, GudangFarConfigRepo>();
        return services;
    }
}
