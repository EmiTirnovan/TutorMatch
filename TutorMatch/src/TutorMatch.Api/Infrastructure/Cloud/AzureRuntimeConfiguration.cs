using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;

namespace TutorMatch.Api.Infrastructure.Cloud;

/// <summary>
/// Cloud-safe HTTP runtime configuration helpers for running TutorMatch behind
/// Azure Container Apps (Envoy reverse proxy) and environment-variable configuration.
/// </summary>
public static class AzureRuntimeConfiguration
{
    public const int DefaultForwardLimit = 2;

    public static readonly string[] DefaultDevelopmentOrigins =
    [
        "http://localhost:4200",
        "https://localhost:4200"
    ];

    /// <summary>
    /// Configures <see cref="ForwardedHeadersOptions"/> so ASP.NET Core honours
    /// <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> from Azure Container Apps'
    /// internal Envoy ingress (which does not originate from loopback 127.0.0.1).
    /// </summary>
    public static ForwardedHeadersOptions CreateForwardedHeadersOptions()
    {
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = DefaultForwardLimit
        };

        // Azure Container Apps Envoy proxy connects from the ACA virtual network, not loopback.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();

        return options;
    }

    /// <summary>
    /// Resolves allowed CORS origins from either indexed configuration arrays
    /// (<c>AllowedOrigins__0</c>, <c>Cors__AllowedOrigins__0</c>) or a single
    /// comma/semicolon-separated environment variable (<c>AllowedOrigins</c>),
    /// normalizing whitespace and trailing slashes.
    /// </summary>
    public static string[] ResolveAllowedOrigins(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var rawOrigins = ReadOriginsSection(configuration, "AllowedOrigins");
        if (rawOrigins.Length == 0)
        {
            rawOrigins = ReadOriginsSection(configuration, "Cors:AllowedOrigins");
        }

        if (rawOrigins.Length == 0)
        {
            return [.. DefaultDevelopmentOrigins];
        }

        return rawOrigins;
    }

    private static string[] ReadOriginsSection(IConfiguration configuration, string sectionPath)
    {
        var section = configuration.GetSection(sectionPath);
        var values = new List<string>();

        var arrayValues = section.Get<string[]>();
        if (arrayValues is { Length: > 0 })
        {
            values.AddRange(arrayValues);
        }
        else if (!string.IsNullOrWhiteSpace(section.Value))
        {
            values.Add(section.Value);
        }

        return values
            .SelectMany(v => v.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(origin => origin.Trim().TrimEnd('/'))
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
