using System.Security.Claims;
using DoctorAppointment.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DoctorAppointment.Api.Admin;

public record LoginRequest(string? Username, string? Password);
public record AdminResponse(string Username);
public record AdminAppointmentResponse(
    Guid Id, string PatientName, string PatientPhone, string PatientEmail,
    string DoctorName, string Department, VisitType VisitType, string? Location,
    DateTime StartUtc, DateTime CreatedUtc, AppointmentStatus Status);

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
                    a.StartTimeUtc, a.CreatedUtc, a.Status))
                .ToListAsync(ct));
        });
    }
}
