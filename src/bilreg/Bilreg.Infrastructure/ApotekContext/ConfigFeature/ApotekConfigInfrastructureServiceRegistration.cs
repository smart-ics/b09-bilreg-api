using Bilreg.Application.ApotekContext.ConfigFeature;
using Microsoft.Extensions.DependencyInjection;

namespace Bilreg.Infrastructure.ApotekContext.ConfigFeature;

public static class ApotekConfigInfrastructureServiceRegistration
{
    public static IServiceCollection AddApotekConfigFeature(this IServiceCollection services)
    {
        services.AddScoped<IAptConfigDal, AptConfigDal>();
        services.AddScoped<IAptConfigRepo, AptConfigRepo>();
        services.AddScoped<IAptConfigLocalDal, AptConfigLocalDal>();
        services.AddScoped<IAptConfigLocalRepo, AptConfigLocalRepo>();
        return services;
    }
}
