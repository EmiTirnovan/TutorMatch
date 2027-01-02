using FluentAssertions;
using Microsoft.Extensions.Logging;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Persistence;

public class AdminSeederTests
{
    private const string StrongPassword = "Str0ng-Admin-Passw0rd!";

    private readonly FakeUserRepository _userRepository = new();
    private readonly BCryptPasswordHasher _passwordHasher = new();

    private static AdminSeedOptions ValidOptions() => new()
    {
        Email = "Admin@TutorMatch.ro",
        Password = StrongPassword,
        FullName = "Platform Admin"
    };

    private AdminSeedOutcome Seed(AdminSeedOptions options, ILogger? logger = null) =>
        AdminSeeder.SeedIfConfigured(options, _userRepository, _passwordHasher, logger);

    [Fact]
    public void Given_ValidConfiguration_When_Seeding_Then_CreatesAdminWithHashedPassword()
    {
        var outcome = Seed(ValidOptions());

        outcome.Should().Be(AdminSeedOutcome.Created);
        var admin = _userRepository.GetByEmail("admin@tutormatch.ro");
        admin.Should().NotBeNull();
        admin!.Role.Should().Be(UserRoles.Admin);
        admin.FullName.Should().Be("Platform Admin");
        admin.PasswordHash.Should().NotBe(StrongPassword);
        _passwordHasher.VerifyPassword(StrongPassword, admin.PasswordHash!).Should().BeTrue();
        admin.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public void Given_AdminAlreadySeeded_When_SeedingAgain_Then_IsIdempotentAndKeepsOriginalPassword()
    {
        Seed(ValidOptions());
        var originalHash = _userRepository.GetByEmail("admin@tutormatch.ro")!.PasswordHash;

        var changed = ValidOptions();
        changed.Password = "Another-Str0ng-Passw0rd!";
        var outcome = Seed(changed);

        outcome.Should().Be(AdminSeedOutcome.AlreadyExists);
        _userRepository.GetAll().Should().HaveCount(1);
        _userRepository.GetByEmail("admin@tutormatch.ro")!.PasswordHash.Should().Be(originalHash);
    }

    [Fact]
    public void Given_NoConfiguration_When_Seeding_Then_DoesNothing()
    {
        var outcome = Seed(new AdminSeedOptions());

        outcome.Should().Be(AdminSeedOutcome.NotConfigured);
        _userRepository.GetAll().Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, StrongPassword, "Admin")]
    [InlineData("admin@tutormatch.ro", null, "Admin")]
    [InlineData("admin@tutormatch.ro", StrongPassword, null)]
    [InlineData("admin@tutormatch.ro", StrongPassword, "   ")]
    [InlineData("not-an-email", StrongPassword, "Admin")]
    public void Given_PartialOrInvalidConfiguration_When_Seeding_Then_SkipsWithoutCreatingUser(
        string? email, string? password, string? fullName)
    {
        var outcome = Seed(new AdminSeedOptions { Email = email, Password = password, FullName = fullName });

        outcome.Should().Be(AdminSeedOutcome.InvalidConfiguration);
        _userRepository.GetAll().Should().BeEmpty();
    }

    [Fact]
    public void Given_PasswordShorterThanMinimum_When_Seeding_Then_SkipsWithoutCreatingUser()
    {
        var options = ValidOptions();
        options.Password = new string('x', AdminSeedOptions.MinPasswordLength - 1);

        var outcome = Seed(options);

        outcome.Should().Be(AdminSeedOutcome.InvalidConfiguration);
        _userRepository.GetAll().Should().BeEmpty();
    }

    [Fact]
    public void Given_PasswordOfExactlyMinimumLength_When_Seeding_Then_CreatesAdmin()
    {
        var options = ValidOptions();
        options.Password = new string('x', AdminSeedOptions.MinPasswordLength);

        Seed(options).Should().Be(AdminSeedOutcome.Created);
    }

    [Fact]
    public void Given_EmailOfExistingNonAdmin_When_Seeding_Then_DoesNotPromoteOrModifyTheAccount()
    {
        var student = new User(Guid.NewGuid(), "admin@tutormatch.ro", "student-hash", "Student", UserRoles.Student);
        _userRepository.Add(student);

        var outcome = Seed(ValidOptions());

        outcome.Should().Be(AdminSeedOutcome.EmailBelongsToNonAdmin);
        var stored = _userRepository.GetByEmail("admin@tutormatch.ro")!;
        stored.Role.Should().Be(UserRoles.Student);
        stored.PasswordHash.Should().Be("student-hash");
    }

    [Fact]
    public void Given_ExistingNonAdminWithShortConfiguredPassword_When_Seeding_Then_ReportsExistingAccountFirst()
    {
        var student = new User(Guid.NewGuid(), "admin@tutormatch.ro", "student-hash", "Student", UserRoles.Student);
        _userRepository.Add(student);
        var options = ValidOptions();
        options.Password = "short";

        Seed(options).Should().Be(AdminSeedOutcome.EmailBelongsToNonAdmin);
    }

    [Fact]
    public void Given_Seeding_When_LoggingOutcomes_Then_PasswordIsNeverLogged()
    {
        var logger = new CapturingLogger();

        Seed(ValidOptions(), logger);
        var tooShort = ValidOptions();
        tooShort.Email = "other@tutormatch.ro";
        tooShort.Password = "short-pwd";
        Seed(tooShort, logger);

        logger.Messages.Should().NotBeEmpty();
        logger.Messages.Should().NotContain(m => m.Contains(StrongPassword) || m.Contains("short-pwd"));
    }

    [Fact]
    public void Given_NullArguments_When_Seeding_Then_ThrowsArgumentNullException()
    {
        var noOptions = () => AdminSeeder.SeedIfConfigured(null!, _userRepository, _passwordHasher);
        var noRepository = () => AdminSeeder.SeedIfConfigured(ValidOptions(), null!, _passwordHasher);
        var noHasher = () => AdminSeeder.SeedIfConfigured(ValidOptions(), _userRepository, null!);

        noOptions.Should().Throw<ArgumentNullException>();
        noRepository.Should().Throw<ArgumentNullException>();
        noHasher.Should().Throw<ArgumentNullException>();
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
