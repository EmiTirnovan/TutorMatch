using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Login;
using TutorMatch.Api.Features.Auth.Register;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Tests.Features.Admin;

// Boots the real API on an in-memory SQLite database with the initial admin seeded from configuration.
public abstract class AdminIntegrationTestBase : IDisposable
{
    protected const string AdminEmail = "seed.admin@tutormatch.ro";
    protected const string AdminPassword = "Integration-Admin-Pass-1!";
    protected const string UserPassword = "Password123!";

    private readonly SqliteConnection _connection;
    protected WebApplicationFactory<Program> Factory { get; }
    protected HttpClient Client { get; }

    protected AdminIntegrationTestBase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["AdminSeed:Email"] = AdminEmail,
                    ["AdminSeed:Password"] = AdminPassword,
                    ["AdminSeed:FullName"] = "Seeded Admin"
                }));

            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<TutorMatchDbContext>(options => options.UseSqlite(_connection));
            });
        });

        Client = Factory.CreateClient();
    }

    protected async Task<AuthResponse> LoginAsync(string email, string password)
    {
        var response = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    protected async Task<AuthResponse> RegisterAsync(string email, string role, string fullName = "Test Person")
    {
        var response = await Client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(email, UserPassword, fullName, role));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    protected async Task<AuthResponse> LoginAsAdminAsync()
    {
        var admin = await LoginAsync(AdminEmail, AdminPassword);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);
        return admin;
    }

    protected void ClearAuth() => Client.DefaultRequestHeaders.Authorization = null;

    protected T WithDb<T>(Func<TutorMatchDbContext, T> action)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        return action(db);
    }

    public void Dispose()
    {
        Client.Dispose();
        Factory.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}
