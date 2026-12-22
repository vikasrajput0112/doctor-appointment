using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DoctorAppointment.Api.Booking;
using DoctorAppointment.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DoctorAppointment.Api.Tests;

/// <summary>
/// Every sample doctor works 10:00-13:00 and 17:00-20:00 India time, Monday to Saturday, in 15 minute slots.
/// Each test uses its own date because they share one database.
/// </summary>
public class BookingTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly HttpClient _client = factory.CreateClient();

    public void Dispose()
    {
        factory.Clock.Now = TestClock.Start;
        factory.Emails.Fail = false;
    }

    /// <summary>10:00 India time on the given January 2027 day.</summary>
    private static DateTimeOffset TenAm(int day) => new(2027, 1, day, 4, 30, 0, TimeSpan.Zero);

    private Task<HttpResponseMessage> Book(DateTimeOffset start, string email = "patient@example.com", int doctorId = 1, string? visitType = "InPerson") =>
        _client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId, startUtc = start, visitType, patientName = "Test Patient", patientEmail = email, patientPhone = "+91 9876543210",
        });

    private async Task<List<SlotResponse>> AllSlots(string date) =>
        (await _client.GetFromJsonAsync<List<SlotResponse>>($"/api/doctors/1/slots?date={date}"))!;

    /// <summary>Start times that can still be booked.</summary>
    private async Task<List<DateTime>> Slots(string date) =>
        (await AllSlots(date)).Where(s => s.Available).Select(s => s.StartUtc).ToList();

    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static async Task<AppointmentResponse> Read(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentResponse>(Json))!;
    }

    private static async Task<string> Token(HttpResponseMessage response) => (await Read(response)).Token;

    [Fact]
    public async Task Slots_follow_working_hours_in_clinic_time()
    {
        var slots = await Slots("2027-01-05");
        Assert.Equal(24, slots.Count);
        Assert.Equal(TenAm(5).UtcDateTime, slots[0]);
        Assert.Equal(new DateTime(2027, 1, 5, 14, 15, 0), slots[^1]); // 19:45 India
    }

    [Fact]
    public async Task No_slots_on_days_off_past_days_or_too_far_ahead()
    {
        Assert.Empty(await Slots("2027-01-10")); // Sunday
        Assert.Empty(await Slots("2027-01-02"));
        Assert.Empty(await Slots("2027-04-05"));
    }

    [Fact]
    public async Task Slots_earlier_today_are_hidden()
    {
        factory.Clock.Now = TenAm(4).AddMinutes(20); // 10:20
        Assert.Equal(TenAm(4).AddMinutes(30).UtcDateTime, (await Slots("2027-01-04"))[0]);
    }

    [Fact]
    public async Task Doctor_on_leave_has_no_slots_and_cannot_be_booked()
    {
        await factory.WithDbAsync(async db =>
        {
            db.DoctorLeaves.Add(new() { DoctorId = 1, StartDate = new(2027, 1, 20), EndDate = new(2027, 1, 21) });
            await db.SaveChangesAsync();
        });
        Assert.Empty(await Slots("2027-01-21"));
        Assert.Equal(HttpStatusCode.Conflict, (await Book(TenAm(21))).StatusCode);
        Assert.NotEmpty(await Slots("2027-01-22"));
    }

    [Fact]
    public async Task Booking_removes_the_slot_and_can_be_viewed_with_its_token()
    {
        var token = await Token(await Book(TenAm(6)));
        Assert.DoesNotContain(TenAm(6).UtcDateTime, await Slots("2027-01-06"));

        var found = await _client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{token}", Json);
        Assert.Equal("Confirmed", found!.Status);
        Assert.Equal(TenAm(6).UtcDateTime, found.StartUtc);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/appointments/wrong")).StatusCode);
    }

    [Fact]
    public async Task Booked_slots_are_listed_as_unavailable_until_cancelled()
    {
        var token = await Token(await Book(TenAm(26)));
        var slots = await AllSlots("2027-01-26");
        Assert.Equal(24, slots.Count);
        Assert.Equal(TenAm(26).UtcDateTime, Assert.Single(slots, s => !s.Available).StartUtc);

        await _client.PostAsync($"/api/appointments/{token}/cancel", null);
        Assert.All(await AllSlots("2027-01-26"), s => Assert.True(s.Available));
    }

    [Fact]
    public async Task Twenty_patients_booking_one_slot_together_gives_exactly_one_booking()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Book(TenAm(7), $"race{i}@example.com")));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Database_rejects_a_double_booking_even_without_the_availability_check()
    {
        await Token(await Book(TenAm(8)));
        await factory.WithDbAsync(async db =>
        {
            var start = TenAm(8).UtcDateTime;
            db.Appointments.Add(new()
            {
                Id = Guid.NewGuid(), AccessToken = "duplicate", DoctorId = 1, StartTimeUtc = start,
                EndTimeUtc = start.AddMinutes(15), PatientName = "X", PatientEmail = "x@example.com", PatientPhone = "1",
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task Times_that_are_not_real_slots_are_rejected()
    {
        Assert.Equal(HttpStatusCode.Conflict, (await Book(TenAm(11).AddMinutes(7))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Book(TenAm(11).AddHours(4))).StatusCode); // 14:00, closed
        Assert.Equal(HttpStatusCode.NotFound, (await Book(TenAm(11), doctorId: 999)).StatusCode);
    }

    [Fact]
    public async Task Invalid_patient_details_are_rejected()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Book(TenAm(12), "not-an-email")).StatusCode);
        Assert.Contains(TenAm(12).UtcDateTime, await Slots("2027-01-12"));
    }

    [Fact]
    public async Task Confirmation_then_reminder_are_each_sent_once()
    {
        const string email = "notify@example.com";
        var token = await Token(await Book(TenAm(13), email));

        await factory.SendDueEmailsAsync();
        await factory.SendDueEmailsAsync();
        var confirmation = Assert.Single(factory.Emails.Sent, e => e.To == email);
        Assert.StartsWith("Appointment confirmed", confirmation.Subject);
        Assert.Contains("Wednesday, 13 January 2027 at 10:00 AM", confirmation.Body);
        Assert.Contains($"/#/booking/{token}", confirmation.Body);

        factory.Clock.Now = TenAm(12).AddMinutes(1);
        await factory.SendDueEmailsAsync();
        Assert.Equal(2, factory.Emails.Sent.Count(e => e.To == email));
        Assert.StartsWith("Appointment reminder", factory.Emails.Sent.Last(e => e.To == email).Subject);
    }

    [Fact]
    public async Task Failed_email_keeps_the_booking_and_is_retried()
    {
        const string email = "retry@example.com";
        factory.Emails.Fail = true;
        await Token(await Book(TenAm(14), email));
        await factory.SendDueEmailsAsync();
        Assert.DoesNotContain(factory.Emails.Sent, e => e.To == email);

        factory.Emails.Fail = false;
        factory.Clock.Now = TestClock.Start.AddMinutes(6);
        await factory.SendDueEmailsAsync();
        Assert.Single(factory.Emails.Sent, e => e.To == email);
    }

    [Fact]
    public async Task Cancelling_frees_the_slot_and_sends_only_a_cancellation()
    {
        const string email = "cancel@example.com";
        var token = await Token(await Book(TenAm(15), email));

        var cancels = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => _client.PostAsync($"/api/appointments/{token}/cancel", null)));
        Assert.All(cancels, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));

        await factory.SendDueEmailsAsync();
        Assert.StartsWith("Appointment cancelled", Assert.Single(factory.Emails.Sent, e => e.To == email).Subject);
        await Token(await Book(TenAm(15), "next@example.com"));
    }

    [Fact]
    public async Task Sample_data_has_every_city_and_department()
    {
        var locations = await _client.GetFromJsonAsync<List<LocationResponse>>("/api/locations");
        var doctors = await _client.GetFromJsonAsync<List<DoctorResponse>>("/api/doctors");
        Assert.Equal(10, locations!.Count);
        Assert.Equal(20, doctors!.Count(d => d.LocationId != null));
        Assert.Equal(20, doctors!.Where(d => d.LocationId != null).Select(d => d.Department).Distinct().Count());
        Assert.All(locations, l => Assert.Equal(2, doctors!.Count(d => d.LocationId == l.Id)));
    }

    [Fact]
    public async Task In_person_booking_records_the_city_and_online_booking_does_not()
    {
        const string email = "visit@example.com";
        var visit = await Read(await Book(TenAm(18), email));
        var online = await Read(await Book(TenAm(18).AddMinutes(15), email, visitType: "Online"));
        Assert.Equal((VisitType.InPerson, VisitType.Online), (visit.VisitType, online.VisitType));
        Assert.NotNull(visit.Location);
        Assert.Null(online.Location);

        await factory.SendDueEmailsAsync();
        var bodies = factory.Emails.Sent.Where(e => e.To == email).Select(e => e.Body).ToList();
        Assert.Contains(bodies, b => b.Contains($"in-person visit at our {visit.Location} hospital"));
        Assert.Contains(bodies, b => b.Contains("online consultation"));
    }

    [Fact]
    public async Task Online_and_in_person_bookings_share_the_same_slots()
    {
        await Token(await Book(TenAm(19), visitType: "Online"));
        Assert.Equal(HttpStatusCode.Conflict, (await Book(TenAm(19))).StatusCode);
    }

    [Fact]
    public async Task Visit_type_must_be_valid()
    {
        foreach (var value in new[] { null, "Telepathy" })
            Assert.Equal(HttpStatusCode.BadRequest, (await Book(TenAm(23), visitType: value)).StatusCode);
    }

    [Fact]
    public async Task Doctor_without_a_location_can_only_be_booked_online()
    {
        var doctor = new Doctor { Name = "Online Doctor", Department = "Test", Specialty = "Test" };
        doctor.Schedules.Add(new() { DayOfWeek = TenAm(25).DayOfWeek, StartTime = new(10, 0), EndTime = new(11, 0) });
        await factory.WithDbAsync(async db => { db.Doctors.Add(doctor); await db.SaveChangesAsync(); });

        Assert.Equal(HttpStatusCode.BadRequest, (await Book(TenAm(25), doctorId: doctor.Id)).StatusCode);
        await Token(await Book(TenAm(25), doctorId: doctor.Id, visitType: "Online"));
    }

    [Fact]
    public async Task Started_appointment_cannot_be_cancelled()
    {
        var token = await Token(await Book(TenAm(16)));
        factory.Clock.Now = TenAm(16).AddMinutes(1);
        Assert.Equal(HttpStatusCode.Conflict,
            (await _client.PostAsync($"/api/appointments/{token}/cancel", null)).StatusCode);
    }
}
