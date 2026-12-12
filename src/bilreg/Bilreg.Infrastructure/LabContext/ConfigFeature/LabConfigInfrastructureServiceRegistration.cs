using Bilreg.Application.LabContext.ConfigFeature;
using Microsoft.Extensions.DependencyInjection;

namespace Bilreg.Infrastructure.LabContext.ConfigFeature;

public static class LabConfigInfrastructureServiceRegistration
{
    public static IServiceCollection AddLabConfigFeature(this IServiceCollection services)
    {
        services.AddScoped<ILabConfigDal, LabConfigDal>();
        services.AddScoped<ILabConfigRepo, LabConfigRepo>();
        return services;
    }
}
