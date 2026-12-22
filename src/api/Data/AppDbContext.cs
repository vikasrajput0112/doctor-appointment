using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DoctorAppointment.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<DoctorLeave> DoctorLeaves => Set<DoctorLeave>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<DateTime>().HaveConversion<UtcConverter>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Location>(e =>
        {
            e.Property(l => l.Name).HasMaxLength(100);
            e.HasIndex(l => l.Name).IsUnique();
        });

        model.Entity<Doctor>(e =>
        {
            e.Property(d => d.Name).HasMaxLength(100);
            e.Property(d => d.Department).HasMaxLength(100);
            e.Property(d => d.Specialty).HasMaxLength(100);
            e.HasOne(d => d.Location).WithMany().HasForeignKey(d => d.LocationId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Doctors_SlotMinutes", "[SlotMinutes] BETWEEN 5 AND 240"));
        });

        model.Entity<Appointment>(e =>
        {
            e.Property(a => a.Id).ValueGeneratedNever();
            e.Property(a => a.AccessToken).HasMaxLength(64);
            e.Property(a => a.PatientName).HasMaxLength(100);
            e.Property(a => a.PatientEmail).HasMaxLength(254);
            e.Property(a => a.PatientPhone).HasMaxLength(20);
            e.Property(a => a.AddedBy).HasMaxLength(50);
            // Concurrency token: if two cancel requests race, only one takes effect.
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            // Bookings made before online consultations existed were all in person.
            e.Property(a => a.VisitType).HasConversion<string>().HasMaxLength(20)
                .HasDefaultValue(VisitType.InPerson).HasSentinel((VisitType)(-1));
            e.HasOne(a => a.Location).WithMany().HasForeignKey(a => a.LocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(a => a.AccessToken).IsUnique();
            e.HasOne(a => a.Doctor).WithMany().HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);

            // The database itself refuses a second active booking for the same doctor and time.
            e.HasIndex(a => new { a.DoctorId, a.StartTimeUtc })
                .IsUnique()
                .HasDatabaseName("UX_Doctor_Slot")
                .HasFilter("[Status] <> N'Cancelled'");
        });

        model.Entity<AdminUser>(e =>
        {
            e.Property(u => u.Username).HasMaxLength(50);
            e.Property(u => u.PasswordHash).HasMaxLength(200);
            e.HasIndex(u => u.Username).IsUnique();
        });

        model.Entity<Notification>(e =>
        {
            e.Property(n => n.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(n => n.LastError).HasMaxLength(500);
            e.HasIndex(n => n.NextAttemptUtc).HasFilter("[SentUtc] IS NULL");
        });
    }

    /// <summary>SQL Server does not store the time zone kind, so mark values as UTC when reading.</summary>
    private class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
