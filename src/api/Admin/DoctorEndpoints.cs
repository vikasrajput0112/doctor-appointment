using System.ComponentModel.DataAnnotations;
using DoctorAppointment.Api.Booking;
using DoctorAppointment.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DoctorAppointment.Api.Admin;

public record Session(TimeOnly Start, TimeOnly End);

public class DoctorRequest : IValidatableObject
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 2)]
    public string Department { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 2)]
    public string Specialty { get; set; } = "";

    /// <summary>Leave empty for a doctor who only consults online.</summary>
    [StringLength(100)]
    public string? City { get; set; }

    [Range(5, 240)]
    public int SlotMinutes { get; set; }

    [Required, MinLength(1, ErrorMessage = "Choose at least one working day.")]
    public List<DayOfWeek> Days { get; set; } = [];

    [Required, MinLength(1, ErrorMessage = "Add working hours.")]
    public List<Session> Sessions { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var ordered = Sessions.OrderBy(s => s.Start).ToList();
        if (ordered.Any(s => s.Start.ToTimeSpan() + TimeSpan.FromMinutes(SlotMinutes) > s.End.ToTimeSpan()))
            yield return new("Working hours must end after they start, with room for at least one appointment.", [nameof(Sessions)]);
        else if (ordered.Zip(ordered.Skip(1)).Any(pair => pair.Second.Start < pair.First.End))
            yield return new("The two sets of working hours overlap.", [nameof(Sessions)]);
    }
}

public record OffboardRequest(bool CancelAppointments);

public record AdminDoctorResponse(
    int Id, string Name, string Department, string Specialty, string? City, int SlotMinutes, bool IsActive,
    IEnumerable<DayOfWeek> Days, IEnumerable<Session> Sessions, int UpcomingAppointments);

public static class DoctorEndpoints
{
    public static void MapDoctorEndpoints(this RouteGroupBuilder admin)
    {
        var doctors = admin.MapGroup("/doctors");

        doctors.MapGet("/", async (AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var rows = await db.Doctors.AsNoTracking().OrderBy(d => d.Name)
                .Select(d => new
                {
                    Doctor = d, City = d.Location!.Name, d.Schedules,
                    Upcoming = db.Appointments.Count(a =>
                        a.DoctorId == d.Id && a.Status == AppointmentStatus.Confirmed && a.StartTimeUtc > now),
                })
                .ToListAsync(ct);
            return rows.Select(r => new AdminDoctorResponse(
                r.Doctor.Id, r.Doctor.Name, r.Doctor.Department, r.Doctor.Specialty, r.City,
                r.Doctor.SlotMinutes, r.Doctor.IsActive,
                r.Schedules.Select(s => s.DayOfWeek).Distinct().Order(),
                r.Schedules.Select(s => new Session(s.StartTime, s.EndTime)).Distinct().OrderBy(s => s.Start),
                r.Upcoming));
        });

        doctors.MapPost("/", async (DoctorRequest request, AppDbContext db, CancellationToken ct) =>
        {
            if (Validation.Check(request) is { } invalid) return invalid;
            var doctor = new Doctor { Name = "", Department = "", Specialty = "" };
            await ApplyAsync(doctor, request, db, ct);
            db.Doctors.Add(doctor);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new { doctor.Id });
        });

        doctors.MapPut("/{id:int}", async (int id, DoctorRequest request, AppDbContext db, CancellationToken ct) =>
        {
            if (Validation.Check(request) is { } invalid) return invalid;
            var doctor = await db.Doctors.Include(d => d.Schedules).SingleOrDefaultAsync(d => d.Id == id, ct);
            if (doctor is null) return Results.NotFound();
            await ApplyAsync(doctor, request, db, ct);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Offboarding hides the doctor from patients but keeps them, so past bookings still show who was seen.
        doctors.MapPost("/{id:int}/offboard", async (
            int id, OffboardRequest request, AppDbContext db, BookingService booking, TimeProvider clock, CancellationToken ct) =>
        {
            // Stop new bookings first, then deal with the ones already made.
            var found = await db.Doctors.Where(d => d.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsActive, false), ct);
            if (found == 0) return Results.NotFound();
            if (!request.CancelAppointments) return Results.NoContent();

            var now = clock.GetUtcNow().UtcDateTime;
            var upcoming = await db.Appointments
                .Where(a => a.DoctorId == id && a.Status == AppointmentStatus.Confirmed && a.StartTimeUtc > now)
                .Select(a => a.Id).ToListAsync(ct);
            foreach (var appointment in upcoming) await booking.CancelAsync(appointment, ct);
            return Results.NoContent();
        });

        doctors.MapPost("/{id:int}/onboard", async (int id, AppDbContext db, CancellationToken ct) =>
            await db.Doctors.Where(d => d.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsActive, true), ct) == 0
                ? Results.NotFound() : Results.NoContent());

        doctors.MapGet("/{id:int}/slots", async (int id, DateOnly date, BookingService booking, CancellationToken ct) =>
            await booking.GetSlotsAsync(id, date, ct, includeCurrent: true) is { } slots
                ? Results.Ok(slots) : Results.NotFound());
    }

    private static async Task ApplyAsync(Doctor doctor, DoctorRequest request, AppDbContext db, CancellationToken ct)
    {
        // Reuse the existing spelling of a department or city, so "ent" does not become a second ENT.
        // The database compares text without upper/lower case.
        var department = request.Department.Trim();
        doctor.Department = await db.Doctors.Where(d => d.Department == department)
            .Select(d => d.Department).FirstOrDefaultAsync(ct) ?? department;

        var city = request.City?.Trim();
        doctor.Location = string.IsNullOrEmpty(city) ? null
            : await db.Locations.SingleOrDefaultAsync(l => l.Name == city, ct) ?? new Location { Name = city };
        if (doctor.Location is null) doctor.LocationId = null;

        doctor.Name = request.Name.Trim();
        doctor.Specialty = request.Specialty.Trim();
        doctor.SlotMinutes = request.SlotMinutes;
        doctor.Schedules.Clear();
        doctor.Schedules.AddRange(
            from day in request.Days.Distinct()
            from session in request.Sessions
            select new DoctorSchedule { DayOfWeek = day, StartTime = session.Start, EndTime = session.End });
    }
}
