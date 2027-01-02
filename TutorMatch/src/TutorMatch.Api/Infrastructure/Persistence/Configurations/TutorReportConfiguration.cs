using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Infrastructure.Persistence.Configurations;

// EF Core configuration is infrastructure glue and is excluded from unit-test coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TutorReportConfiguration : IEntityTypeConfiguration<TutorReport>
{
    public void Configure(EntityTypeBuilder<TutorReport> builder)
    {
        builder.ToTable("TutorReports");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id)
            .ValueGeneratedNever();

        builder.Property(r => r.TutorId).IsRequired();
        builder.Property(r => r.ReporterUserId).IsRequired();

        builder.Property(r => r.Reason)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(r => r.Description)
            .IsRequired()
            .HasMaxLength(InputSanitizer.MaxReportDescriptionLength);

        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(r => r.AdminNotes)
            .HasMaxLength(InputSanitizer.MaxAdminNotesLength);

        builder.Property(r => r.CreatedAt).IsRequired();

        builder.Ignore(r => r.IsActive);

        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => new { r.ReporterUserId, r.TutorId });

        builder.HasOne<Tutor>()
            .WithMany()
            .HasForeignKey(r => r.TutorId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.ReporterUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.ReviewedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Session>()
            .WithMany()
            .HasForeignKey(r => r.SessionId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
