using System.Diagnostics.CodeAnalysis;
using Microsoft.OpenApi;

namespace TutorMatch.Api.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerConfiguration(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v2", new OpenApiInfo
            {
                Title = "TutorMatch API v2",
                Version = "v2",
                Description = "TutorMatch API Version 2 - Next generation endpoints with subject selection and custom details."
            });
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "TutorMatch API v1",
                Version = "v1",
                Description = "TutorMatch API Version 1"
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "Bearer",
                BearerFormat = "JWT"
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
            options.DocInclusionPredicate((docName, apiDesc) =>
            {
                if (string.IsNullOrEmpty(apiDesc.GroupName))
                {
                    return true;
                }

                return string.Equals(apiDesc.GroupName, docName, StringComparison.OrdinalIgnoreCase);
            });
        });

        return services;
    }

    public static WebApplication UseSwaggerInDevelopment(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v2/swagger.json", "TutorMatch API v2 (Current)");
                options.SwaggerEndpoint("/swagger/v1/swagger.json", "TutorMatch API v1");
            });
        }

        return app;
    }
}
