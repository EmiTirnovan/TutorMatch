using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Tests.Common;

public static class TestJwtAuthHelper
{
    public static string GenerateToken(
        IServiceProvider services,
        Guid userId,
        string role = "Student",
        string? email = null,
        string fullName = "Test User")
    {
        using var scope = services.CreateScope();
        var generator = scope.ServiceProvider.GetRequiredService<IJwtTokenGenerator>();
        var user = new User(
            userId,
            email ?? $"{role.ToLowerInvariant()}-{userId:N}@tutormatch.test",
            "hashed-password",
            fullName,
            role);
        return generator.GenerateToken(user);
    }

    public static void AuthenticateAs(
        this HttpClient client,
        WebApplicationFactory<Program> factory,
        Guid userId,
        string role = "Student",
        string? email = null,
        string fullName = "Test User")
    {
        var token = GenerateToken(factory.Services, userId, role, email, fullName);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public static void ClearAuth(this HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = null;
    }
}
