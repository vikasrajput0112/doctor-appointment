using System.ComponentModel.DataAnnotations;
using DoctorAppointment.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DoctorAppointment.Api.Booking;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/clinic", (IOptions<ClinicOptions> clinic, TimeProvider clock) => new ClinicResponse(
            clinic.Value.Name, clinic.Value.TimeZone,
            DateOnly.FromDateTime(clinic.Value.ToLocal(clock.GetUtcNow().UtcDateTime)),
            clinic.Value.MaxDaysAhead));

        api.MapGet("/locations", (AppDbContext db, CancellationToken ct) => db.Locations.AsNoTracking()
            .OrderBy(l => l.Name)
            .Select(l => new LocationResponse(l.Id, l.Name))
            .ToListAsync(ct));

        api.MapGet("/doctors", (AppDbContext db, CancellationToken ct) => db.Doctors.AsNoTracking()
            .Where(d => d.IsActive).OrderBy(d => d.Name)
            .Select(d => new DoctorResponse(
                d.Id, d.Name, d.Department, d.Specialty, d.LocationId, d.SlotMinutes))
            .ToListAsync(ct));

        api.MapGet("/doctors/{id:int}/slots", async (int id, DateOnly date, BookingService booking, CancellationToken ct) =>
            await booking.GetFreeSlotsAsync(id, date, ct) is { } slots ? Results.Ok(slots) : Results.NotFound());

        api.MapPost("/appointments", async (BookingRequest request, BookingService booking, CancellationToken ct) =>
        {
            var errors = new List<ValidationResult>();
            if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
                return Results.ValidationProblem(errors
                    .GroupBy(e => e.MemberNames.FirstOrDefault() ?? "")
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage ?? "Invalid value.").ToArray()));

            var (outcome, appointment) = await booking.BookAsync(request, ct);
            return outcome switch
            {
                BookingOutcome.Booked => Results.Created(
                    $"/api/appointments/{appointment!.AccessToken}", AppointmentResponse.From(appointment)),
                BookingOutcome.DoctorNotFound => Results.NotFound(),
                BookingOutcome.OnlineOnly => Results.Problem(
                    "This doctor offers online consultations only.", statusCode: 400),
                _ => Results.Problem("This slot is no longer available. Please choose another time.", statusCode: 409),
            };
        });

        api.MapGet("/appointments/{token}", async (string token, BookingService booking, CancellationToken ct) =>
            await booking.FindAsync(token, ct) is { } a ? Results.Ok(AppointmentResponse.From(a)) : Results.NotFound());

        api.MapPost("/appointments/{token}/cancel", async (string token, BookingService booking, CancellationToken ct) =>
            await booking.CancelAsync(token, ct) switch
            {
                CancelOutcome.Cancelled => Results.NoContent(),
                CancelOutcome.NotFound => Results.NotFound(),
                _ => Results.Problem("This appointment has already started and cannot be cancelled.", statusCode: 409),
            });
    }
}
