using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bilreg.Api.Authorization;
using Bilreg.Api.Controllers.ApotekContext;
using Bilreg.Api.Filters;
using Bilreg.Api.Hubs;
using Bilreg.Api.SignalR;
using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.BedUsageContext.WardCockpitFeature;
using Bilreg.Application.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.Extensions.Options;
using Nuna.Lib.ActionResultHelper;
using System.Text.Json;

namespace Bilreg.Api.Configurations;

public static class PresentationService
{

    public static IServiceCollection AddPresentation(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<AdmissionQueueApiOptions>,AdmissionQueueApiOptionsValidator>();
        services.AddOptions<AdmissionQueueApiOptions>()
            .Bind(configuration.GetSection(AdmissionQueueApiOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IAdmissionQueueRolloutConfig, AdmissionQueueRolloutConfig>();
        services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new FlexibleTimeOnlyJsonConverter());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = string.Join("; ",
                        context.ModelState.Values
                            .SelectMany(v => v.Errors)
                            .Select(e => e.ErrorMessage));
                    var payload = new JSend(
                        StatusCodes.Status400BadRequest,
                        "AQ_INVALID_REQUEST",
                        string.IsNullOrWhiteSpace(errors) ? "Invalid request." : errors);
                    return new BadRequestObjectResult(payload);
                };
            });
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SchemaFilter<DefaultExampleSchemaFilter>();
            //c.SchemaFilter<TataRekeningExampleSchemaFilter>();
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
            });
        });

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.IncludeErrorDetails = true;
            options.RequireHttpsMetadata = false;
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidAudience = configuration["Jwt:Audience"],
                ValidIssuer = configuration["Jwt:Issuer"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"] ?? string.Empty))
            };

            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"];
                    var path = context.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(accessToken) &&
                        (path.StartsWithSegments(AdmissionQueueRefreshContracts.HubPath) ||
                         path.StartsWithSegments(WardCockpitContracts.HubPath) ||
                         path.StartsWithSegments(PharmacyQueueContracts.HubPath) ||
                         path.StartsWithSegments(RequestStokContracts.HubPath)))
                    {
                        context.Token = accessToken;
                    }
                    return Task.CompletedTask;
                },
                OnAuthenticationFailed = context =>
                {
                    CreateAuthLogger(context.HttpContext).LogWarning(
                        context.Exception,
                        "JWT authentication failed: {ErrorMessage}",
                        context.Exception.Message);
                    return Task.CompletedTask;
                },

                OnTokenValidated = context =>
                {
                    if (context.Principal?.Identity is ClaimsIdentity identity)
                    {
                        var shortRoles = identity.FindAll("role").Select(c => c.Value).ToList();
                        foreach (var r in shortRoles)
                        {
                            if (!identity.HasClaim(ClaimTypes.Role, r))
                                identity.AddClaim(new Claim(ClaimTypes.Role, r));
                        }

                        var longRoles = identity.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
                        foreach (var r in longRoles)
                        {
                            if (!identity.HasClaim("role", r))
                                identity.AddClaim(new Claim("role", r));
                        }
                    }

                    CreateAuthLogger(context.HttpContext).LogDebug(
                        "JWT token validated for {UserName}",
                        context.Principal?.Identity?.Name ?? "(unknown)");
                    return Task.CompletedTask;
                },

                OnChallenge = context =>
                {
                    CreateAuthLogger(context.HttpContext).LogWarning(
                        "JWT challenge issued: {Error} {ErrorDescription}",
                        context.Error,
                        context.ErrorDescription);
                    context.HandleResponse();
                    if (!string.IsNullOrEmpty(context.Error))
                    {
                        var errorDesc = !string.IsNullOrEmpty(context.ErrorDescription)
                            ? $", error_description=\"{context.ErrorDescription}\""
                            : "";
                        context.Response.Headers.Append("WWW-Authenticate", $"Bearer error=\"{context.Error}\"{errorDesc}");
                    }
                    else
                    {
                        context.Response.Headers.Append("WWW-Authenticate", "Bearer");
                    }
                    context.Response.StatusCode=StatusCodes.Status401Unauthorized;
                    context.Response.ContentType="application/json";
                    return context.Response.WriteAsync(JsonSerializer.Serialize(new JSend(
                        StatusCodes.Status401Unauthorized,"AQ_UNAUTHENTICATED","Authentication is required.")));
                },
                OnForbidden = context =>
                {
                    var path = context.Request.Path.Value ?? string.Empty;
                    var code = path.Contains("/admission-queue/configuration", StringComparison.OrdinalIgnoreCase)
                        ? "AQ_CONFIG_FORBIDDEN"
                        : "AQ_FORBIDDEN";
                    context.Response.StatusCode=StatusCodes.Status403Forbidden;
                    context.Response.ContentType="application/json";
                    return context.Response.WriteAsync(JsonSerializer.Serialize(new JSend(
                        StatusCodes.Status403Forbidden,code,"Access is forbidden.")));
                }
            };
        })
        .AddScheme<AuthenticationSchemeOptions, UsmanConsumerAuthenticationHandler>(
            UsmanConsumerAuthDefaults.AuthenticationScheme,
            _ => { });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(AdmissionQueueConfigurationPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(AdmissionQueueConfigurationPolicies.PermissionId)));
            options.AddPolicy(AdmissionQueueSupervisorOperationPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(AdmissionQueueSupervisorOperationPolicies.PermissionId)));
            options.AddPolicy(ApotekConfigPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new CaseInsensitiveRoleRequirement(ApotekConfigPolicies.AllowedRoles)));
            options.AddPolicy(ApotekConfigLocalPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new CaseInsensitiveRoleRequirement(ApotekConfigLocalPolicies.AllowedRoles)));
            options.AddPolicy(GudangFarConfigPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new CaseInsensitiveRoleRequirement(GudangFarConfigPolicies.AllowedRoles)));
            options.AddPolicy(LabConfigPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new CaseInsensitiveRoleRequirement(LabConfigPolicies.AllowedRoles)));
            options.AddPolicy(ReturBeliSupervisorPolicies.PolicyName, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new CaseInsensitiveRoleRequirement(ReturBeliSupervisorPolicies.AllowedRoles)));
        });
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, CaseInsensitiveRoleAuthorizationHandler>();
        services.AddSignalR();
        services.AddScoped<IWardCockpitEventPublisher, SignalRWardCockpitEventPublisher>();
        services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();
        services.AddScoped<ApotekExceptionFilter>();
        services.AddScoped<AdmisiRanapEnabledFilter>();
        services.AddScoped<JourneyEndpointsEnabledFilter>();
        services.AddScoped<StockLedgerDevSmokeEnabledFilter>();

        services.AddCors(options =>
        {
            options.AddPolicy("corsapp", policy =>
            {
                policy.SetIsOriginAllowed(origin => true)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();
            });
        });

        services.AddHttpContextAccessor();
        
        return services;
    }

    private static ILogger CreateAuthLogger(HttpContext httpContext) =>
        httpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("Bilreg.Api.Authentication");

    private sealed class FlexibleTimeOnlyJsonConverter : JsonConverter<TimeOnly>
    {
        private static readonly string[] AcceptedFormats =
        [
            "HH:mm:ss",
            "HH:mm",
            "H:mm:ss",
            "H:mm",
            "HH:mm:ss.FFFFFFF",
        ];

        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var raw = reader.GetString()?.Trim();
            if (string.IsNullOrEmpty(raw))
                throw new JsonException("TimeOnly value cannot be null or empty.");

            if (TimeOnly.TryParseExact(raw, AcceptedFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                || TimeOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                return parsed;
            }

            throw new JsonException($"Invalid TimeOnly value '{raw}'. Expected HH:mm or HH:mm:ss.");
        }

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        }
    }
}
