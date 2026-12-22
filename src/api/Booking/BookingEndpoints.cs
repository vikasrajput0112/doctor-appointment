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

        // Cities where every doctor has left are not shown to patients.
        api.MapGet("/locations", (AppDbContext db, CancellationToken ct) => db.Locations.AsNoTracking()
            .Where(l => db.Doctors.Any(d => d.LocationId == l.Id && d.IsActive))
            .OrderBy(l => l.Name)
            .Select(l => new LocationResponse(l.Id, l.Name))
            .ToListAsync(ct));

        api.MapGet("/doctors", (AppDbContext db, CancellationToken ct) => db.Doctors.AsNoTracking()
            .Where(d => d.IsActive).OrderBy(d => d.Name)
            .Select(d => new DoctorResponse(
                d.Id, d.Name, d.Department, d.Specialty, d.LocationId, d.SlotMinutes))
            .ToListAsync(ct));

        api.MapGet("/doctors/{id:int}/slots", async (int id, DateOnly date, BookingService booking, CancellationToken ct) =>
            await booking.GetSlotsAsync(id, date, ct) is { } slots ? Results.Ok(slots) : Results.NotFound());

        api.MapPost("/appointments", async (BookingRequest request, BookingService booking, CancellationToken ct) =>
        {
            if (Validation.Check(request) is { } invalid) return invalid;

            return ToResult(await booking.BookAsync(new(
                request.DoctorId, request.StartUtc!.Value.UtcDateTime, request.VisitType!.Value,
                request.PatientName, request.PatientPhone, request.PatientEmail), ct));
        });

        api.MapGet("/appointments/{token}", async (string token, BookingService booking, CancellationToken ct) =>
            await booking.FindAsync(token, ct) is { } a ? Results.Ok(AppointmentResponse.From(a)) : Results.NotFound());

        api.MapPost("/appointments/{token}/cancel", async (string token, BookingService booking, CancellationToken ct) =>
            ToResult(await booking.CancelAsync(token, ct)));
    }

    public static IResult ToResult((BookingOutcome Outcome, Appointment? Appointment) result) => result.Outcome switch
    {
        BookingOutcome.Booked => Results.Created(
            $"/api/appointments/{result.Appointment!.AccessToken}", AppointmentResponse.From(result.Appointment)),
        BookingOutcome.DoctorNotFound => Results.Problem("This doctor is not taking bookings.", statusCode: 404),
        BookingOutcome.OnlineOnly => Results.Problem("This doctor offers online consultations only.", statusCode: 400),
        _ => Results.Problem("This slot is no longer available. Please choose another time.", statusCode: 409),
    };

    public static IResult ToResult(CancelOutcome outcome) => outcome switch
    {
        CancelOutcome.Cancelled => Results.NoContent(),
        CancelOutcome.NotFound => Results.NotFound(),
        _ => Results.Problem("This appointment has already started and cannot be cancelled.", statusCode: 409),
    };
}
