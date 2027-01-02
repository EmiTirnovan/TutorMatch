using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Tests.Common;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

/// <summary>
/// RBAC guard for the whole /api/admin surface. Routes are discovered from the endpoint table, so a
/// new admin endpoint that is not protected makes this test fail instead of slipping through.
/// </summary>
public class AdminRbacTests : AdminIntegrationTestBase
{
    private record AdminRoute(string Method, string Template)
    {
        public string Path => Template.Replace("{id:guid}", Guid.NewGuid().ToString());
        public override string ToString() => $"{Method} {Template}";
    }

    private List<AdminRoute> DiscoverAdminRoutes()
    {
        var dataSource = Factory.Services.GetRequiredService<EndpointDataSource>();
        var routes = new List<AdminRoute>();

        foreach (var endpoint in dataSource.Endpoints.OfType<RouteEndpoint>())
        {
            var template = endpoint.RoutePattern.RawText ?? string.Empty;
            if (!template.StartsWith("/api/admin", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
            routes.AddRange(methods.Select(method => new AdminRoute(method, template)));
        }

        return routes;
    }

    private async Task<HttpStatusCode> SendAsync(AdminRoute route)
    {
        var request = new HttpRequestMessage(new HttpMethod(route.Method), route.Path);
        if (route.Method is "PATCH" or "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await Client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public void Given_AdminModule_When_DiscoveringRoutes_Then_ExactlyTheSixDocumentedRoutesExist()
    {
        var routes = DiscoverAdminRoutes().Select(r => r.ToString());

        routes.Should().BeEquivalentTo(
        [
            "GET /api/admin/overview",
            "GET /api/admin/users",
            "PATCH /api/admin/users/{id:guid}/suspend",
            "PATCH /api/admin/users/{id:guid}/unsuspend",
            "GET /api/admin/tutor-reports",
            "PATCH /api/admin/tutor-reports/{id:guid}"
        ]);
    }

    [Fact]
    public async Task Given_NoAuthentication_When_CallingAnyAdminRoute_Then_Returns401()
    {
        foreach (var route in DiscoverAdminRoutes())
        {
            var status = await SendAsync(route);

            status.Should().Be(HttpStatusCode.Unauthorized, $"{route} must require authentication");
        }
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Tutor")]
    [InlineData("Administrator")]
    public async Task Given_NonAdminRole_When_CallingAnyAdminRoute_Then_Returns403(string role)
    {
        Client.AuthenticateAs(Factory, Guid.NewGuid(), role);

        foreach (var route in DiscoverAdminRoutes())
        {
            var status = await SendAsync(route);

            status.Should().Be(HttpStatusCode.Forbidden, $"role '{role}' must not reach {route}");
        }
    }

    [Fact]
    public async Task Given_AdminRole_When_CallingReadRoutes_Then_IsAuthorized()
    {
        await LoginAsAdminAsync();

        foreach (var path in new[] { "/api/admin/overview", "/api/admin/users", "/api/admin/tutor-reports" })
        {
            var response = await Client.GetAsync(path);

            response.StatusCode.Should().Be(HttpStatusCode.OK, path);
        }
    }
}
