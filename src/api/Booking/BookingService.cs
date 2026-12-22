using System.Security.Cryptography;
using DoctorAppointment.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DoctorAppointment.Api.Booking;

public enum BookingOutcome { Booked, DoctorNotFound, SlotUnavailable, OnlineOnly }
public enum CancelOutcome { Cancelled, NotFound, AlreadyStarted }

/// <summary>A booking to make. <paramref name="AddedBy"/> is the admin's user id for walk-in patients.</summary>
public record NewBooking(
    int DoctorId, DateTime StartUtc, VisitType VisitType,
    string PatientName, string PatientPhone, string? PatientEmail, string? AddedBy = null);

public class BookingService(AppDbContext db, IOptions<ClinicOptions> options, TimeProvider clock)
{
    private readonly ClinicOptions _clinic = options.Value;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Upcoming slots on a clinic-local date, free and booked, or null if the doctor does not exist.</summary>
    /// <param name="includeCurrent">Also offer the slot in progress now, for patients already at the desk.</param>
    public async Task<List<SlotResponse>?> GetSlotsAsync(
        int doctorId, DateOnly date, CancellationToken ct, bool includeCurrent = false)
    {
        var doctor = await db.Doctors.AsNoTracking()
            .Include(d => d.Schedules.Where(s => s.DayOfWeek == date.DayOfWeek))
            .Include(d => d.Leaves.Where(l => l.StartDate <= date && l.EndDate >= date))
            .AsSplitQuery()
            .SingleOrDefaultAsync(d => d.Id == doctorId && d.IsActive, ct);
        if (doctor is null) return null;

        var today = DateOnly.FromDateTime(_clinic.ToLocal(Now));
        if (date < today || date > today.AddDays(_clinic.MaxDaysAhead) || doctor.Leaves.Count > 0) return [];

        var length = TimeSpan.FromMinutes(doctor.SlotMinutes);
        var slots = new SortedSet<DateTime>();
        foreach (var period in doctor.Schedules)
        {
            var end = date.ToDateTime(period.EndTime);
            for (var start = date.ToDateTime(period.StartTime); start + length <= end; start += length)
            {
                var utc = TimeZoneInfo.ConvertTimeToUtc(start, _clinic.Zone);
                if ((includeCurrent ? utc + length : utc) > Now) slots.Add(utc);
            }
        }
        if (slots.Count == 0) return [];

        var from = slots.Min;
        var to = slots.Max + length;
        var booked = await db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled
                        && a.StartTimeUtc < to && a.EndTimeUtc > from)
            .Select(a => new { a.StartTimeUtc, a.EndTimeUtc })
            .ToListAsync(ct);

        // Compare ranges, not just start times, so older bookings still block time if the slot length changes.
        return slots
            .Select(s => new SlotResponse(s, !booked.Any(b => b.StartTimeUtc < s + length && b.EndTimeUtc > s)))
            .ToList();
    }

    public async Task<(BookingOutcome Outcome, Appointment? Appointment)> BookAsync(
        NewBooking request, CancellationToken ct)
    {
        var start = request.StartUtc;
        var localDate = DateOnly.FromDateTime(_clinic.ToLocal(start));

        var slots = await GetSlotsAsync(request.DoctorId, localDate, ct, includeCurrent: request.AddedBy is not null);
        if (slots is null) return (BookingOutcome.DoctorNotFound, null);
        if (!slots.Contains(new SlotResponse(start, Available: true))) return (BookingOutcome.SlotUnavailable, null);

        var doctor = await db.Doctors.Include(d => d.Location).SingleAsync(d => d.Id == request.DoctorId, ct);
        var inPerson = request.VisitType == VisitType.InPerson;
        if (inPerson && doctor.Location is null) return (BookingOutcome.OnlineOnly, null);

        var appointment = new Appointment
        {
            Id = Guid.NewGuid(),
            AccessToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            DoctorId = doctor.Id,
            Doctor = doctor,
            VisitType = request.VisitType,
            Location = inPerson ? doctor.Location : null,
            StartTimeUtc = start,
            EndTimeUtc = start.AddMinutes(doctor.SlotMinutes),
            Status = AppointmentStatus.Confirmed,
            PatientName = request.PatientName.Trim(),
            PatientEmail = request.PatientEmail?.Trim(),
            PatientPhone = request.PatientPhone.Trim(),
            CreatedUtc = Now,
            AddedBy = request.AddedBy,
        };
        if (appointment.PatientEmail is not null)
        {
            appointment.Notifications.Add(new() { Type = NotificationType.Confirmation, NextAttemptUtc = Now });

            var remindAt = start.AddHours(-_clinic.ReminderHoursBefore);
            if (remindAt > Now)
                appointment.Notifications.Add(new() { Type = NotificationType.Reminder, NextAttemptUtc = remindAt });
        }

        db.Appointments.Add(appointment);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Another patient won the slot - unless a dropped connection made EF retry an insert
            // that had in fact succeeded, in which case the row with our id is there.
            if (!await db.Appointments.AsNoTracking().AnyAsync(a => a.Id == appointment.Id, ct))
                return (BookingOutcome.SlotUnavailable, null);
        }
        return (BookingOutcome.Booked, appointment);
    }

    public Task<Appointment?> FindAsync(string token, CancellationToken ct) =>
        db.Appointments.AsNoTracking().Include(a => a.Doctor).Include(a => a.Location)
            .SingleOrDefaultAsync(a => a.AccessToken == token, ct);

    public Task<CancelOutcome> CancelAsync(string token, CancellationToken ct) =>
        CancelAsync(db.Appointments.Where(a => a.AccessToken == token), ct);

    public Task<CancelOutcome> CancelAsync(Guid id, CancellationToken ct) =>
        CancelAsync(db.Appointments.Where(a => a.Id == id), ct);

    private async Task<CancelOutcome> CancelAsync(IQueryable<Appointment> query, CancellationToken ct)
    {
        var appointment = await query
            .Include(a => a.Notifications.Where(n => n.SentUtc == null))
            .SingleOrDefaultAsync(ct);
        if (appointment is null) return CancelOutcome.NotFound;
        if (appointment.Status == AppointmentStatus.Cancelled) return CancelOutcome.Cancelled;
        if (appointment.StartTimeUtc <= Now) return CancelOutcome.AlreadyStarted;

        appointment.Status = AppointmentStatus.Cancelled;
        db.Notifications.RemoveRange(appointment.Notifications);
        if (appointment.PatientEmail is not null)
            db.Notifications.Add(new()
            {
                AppointmentId = appointment.Id, Type = NotificationType.Cancellation, NextAttemptUtc = Now,
            });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A simultaneous request already cancelled it; the result the patient wanted is in place.
        }
        return CancelOutcome.Cancelled;
    }
}
