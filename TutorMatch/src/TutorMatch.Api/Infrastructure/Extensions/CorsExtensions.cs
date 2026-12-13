using System.Diagnostics.CodeAnalysis;
using TutorMatch.Api.Infrastructure.Cloud;

namespace TutorMatch.Api.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class CorsExtensions
{
    public static IServiceCollection AddCorsPolicy(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = AzureRuntimeConfiguration.ResolveAllowedOrigins(configuration);

        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                policy.WithOrigins(allowedOrigins)
                      .AllowAnyHeader()
                      .AllowAnyMethod();
            });
        });

        return services;
    }
}
