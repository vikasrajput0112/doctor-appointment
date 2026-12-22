using System.Security.Claims;
using DoctorAppointment.Api.Booking;
using DoctorAppointment.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DoctorAppointment.Api.Admin;

public record LoginRequest(string? Username, string? Password);
public record AdminResponse(string Username);
public record AdminAppointmentResponse(
    Guid Id, string PatientName, string PatientPhone, string? PatientEmail,
    string DoctorName, string Department, VisitType VisitType, string? Location,
    DateTime StartUtc, DateTime CreatedUtc, AppointmentStatus Status, string? AddedBy);

public static class AdminEndpoints
{
    private const int MaxDays = 100;

    public static void MapAdminEndpoints(this WebApplication app)
    {
        // Everything here needs a signed-in admin, except signing in itself.
        var admin = app.MapGroup("/api/admin").RequireAuthorization();
        admin.AddEndpointFilter((context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store"; // patient details
            return next(context);
        });

        admin.MapPost("/login", async (LoginRequest request, AdminAccounts accounts, HttpContext http, CancellationToken ct) =>
        {
            // The length limit stops huge passwords being used to waste server time on hashing.
            var user = request.Username is { Length: > 0 and <= 50 } name && request.Password is { Length: > 0 and <= 200 } password
                ? await accounts.SignInAsync(name, password, ct)
                : null;
            if (user is null)
                return Results.Problem(
                    "Incorrect user ID or password. After 5 wrong attempts, the account is locked for 15 minutes.",
                    statusCode: 401);

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, user.Username)], CookieAuthenticationDefaults.AuthenticationScheme);
            await http.SignInAsync(new ClaimsPrincipal(identity));
            return Results.Ok(new AdminResponse(user.Username));
        }).AllowAnonymous();

        admin.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            return Results.NoContent();
        });

        admin.MapGet("/me", (ClaimsPrincipal user) => new AdminResponse(user.Identity!.Name!));

        // Dates are clinic-local and both included.
        admin.MapGet("/appointments", async (
            DateOnly from, DateOnly to, AppDbContext db, IOptions<ClinicOptions> clinic, CancellationToken ct) =>
        {
            if (to < from || to.DayNumber - from.DayNumber > MaxDays)
                return Results.Problem($"Choose a date range of up to {MaxDays} days.", statusCode: 400);

            var zone = clinic.Value.Zone;
            var startUtc = TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), zone);
            var endUtc = TimeZoneInfo.ConvertTimeToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
            return Results.Ok(await db.Appointments.AsNoTracking()
                .Where(a => a.StartTimeUtc >= startUtc && a.StartTimeUtc < endUtc)
                .OrderBy(a => a.StartTimeUtc).ThenBy(a => a.CreatedUtc)
                .Select(a => new AdminAppointmentResponse(
                    a.Id, a.PatientName, a.PatientPhone, a.PatientEmail,
                    a.Doctor!.Name, a.Doctor.Department, a.VisitType, a.Location!.Name,
                    a.StartTimeUtc, a.CreatedUtc, a.Status, a.AddedBy))
                .ToListAsync(ct));
        });

        // Walk-in patients, registered by staff at the desk.
        admin.MapPost("/appointments", async (
            WalkInRequest request, ClaimsPrincipal user, BookingService booking, CancellationToken ct) =>
        {
            if (Validation.Check(request) is { } invalid) return invalid;
            return BookingEndpoints.ToResult(await booking.BookAsync(new(
                request.DoctorId, request.StartUtc!.Value.UtcDateTime, VisitType.InPerson,
                request.PatientName, request.PatientPhone, request.PatientEmail, user.Identity!.Name), ct));
        });

        admin.MapPost("/appointments/{id:guid}/cancel", async (Guid id, BookingService booking, CancellationToken ct) =>
            BookingEndpoints.ToResult(await booking.CancelAsync(id, ct)));

        admin.MapDelete("/appointments/{id:guid}", async (
            Guid id, ClaimsPrincipal user, AppDbContext db, TimeProvider clock, ILoggerFactory logs, CancellationToken ct) =>
        {
            // An upcoming patient must be told first, so those bookings have to be cancelled before deleting.
            var now = clock.GetUtcNow().UtcDateTime;
            var deleted = await db.Appointments
                .Where(a => a.Id == id && (a.Status == AppointmentStatus.Cancelled || a.StartTimeUtc <= now))
                .ExecuteDeleteAsync(ct);
            if (deleted == 0)
                return await db.Appointments.AnyAsync(a => a.Id == id, ct)
                    ? Results.Problem("Cancel this appointment before deleting it, so the patient is told.", statusCode: 409)
                    : Results.NotFound();

            logs.CreateLogger("Admin").LogInformation("{Admin} deleted appointment {Id}", user.Identity!.Name, id);
            return Results.NoContent();
        });

        admin.MapDoctorEndpoints();
    }
}
