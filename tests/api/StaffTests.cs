using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DoctorAppointment.Api.Admin;
using DoctorAppointment.Api.Booking;
using DoctorAppointment.Api.Data;
using Microsoft.Extensions.DependencyInjection;

namespace DoctorAppointment.Api.Tests;

/// <summary>Managing doctors, walk-in patients and patients who did not come.</summary>
public class StaffTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _public = factory.CreateClient();
    private readonly HttpClient _staff = factory.CreateClient();

    public async Task InitializeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AdminAccounts>().SetPasswordAsync("desk", "test-only-password");
        var login = await _staff.PostAsJsonAsync("/api/admin/login", new { username = "desk", password = "test-only-password" });
        login.EnsureSuccessStatusCode();
    }

    public Task DisposeAsync()
    {
        factory.Clock.Now = TestClock.Start;
        return Task.CompletedTask;
    }

    private static DateTimeOffset TenAm(int day) => new(2027, 1, day, 4, 30, 0, TimeSpan.Zero);

    private static object Doctor(string name, string department = "Cardiology", string? city = "Lucknow",
        string start = "10:00:00", string end = "12:00:00") => new
        {
            name, department, specialty = "Specialist", city, slotMinutes = 30,
            days = new[] { "Monday", "Tuesday" }, sessions = new[] { new { start, end } },
        };

    private async Task<int> Onboard(object doctor)
    {
        var response = await _staff.PostAsJsonAsync("/api/admin/doctors", doctor);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<List<DoctorResponse>> PublicDoctors() =>
        (await _public.GetFromJsonAsync<List<DoctorResponse>>("/api/doctors"))!;

    private async Task<List<string>> PublicCities() =>
        (await _public.GetFromJsonAsync<List<LocationResponse>>("/api/locations"))!.Select(l => l.Name).ToList();

    private async Task<List<AdminAppointmentResponse>> Bookings() =>
        (await _staff.GetFromJsonAsync<List<AdminAppointmentResponse>>(
            "/api/admin/appointments?from=2027-01-01&to=2027-01-31", Json))!;

    private Task<HttpResponseMessage> WalkIn(int doctorId, DateTimeOffset start, string name, string? email = null) =>
        _staff.PostAsJsonAsync("/api/admin/appointments", new
        {
            doctorId, startUtc = start, patientName = name, patientPhone = "9876543210", patientEmail = email,
        });

    [Fact]
    public async Task Staff_features_need_login()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _public.GetAsync("/api/admin/doctors")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _public.PostAsJsonAsync("/api/admin/doctors", Doctor("X Y"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _public.PostAsJsonAsync("/api/admin/doctors/1/offboard", new { cancelAppointments = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _public.PostAsJsonAsync("/api/admin/appointments", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _public.DeleteAsync($"/api/admin/appointments/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Onboarded_doctor_appears_with_new_city_and_can_be_booked()
    {
        var id = await Onboard(Doctor("Dr. New City", department: "cardiology", city: "Jhansi"));
        var doctor = Assert.Single(await PublicDoctors(), d => d.Id == id);
        Assert.Equal("Cardiology", doctor.Department); // existing spelling is reused
        Assert.Contains("Jhansi", await PublicCities());

        var slots = await _public.GetFromJsonAsync<List<SlotResponse>>($"/api/doctors/{id}/slots?date=2027-01-05");
        Assert.Equal(4, slots!.Count);
        Assert.Empty((await _public.GetFromJsonAsync<List<SlotResponse>>($"/api/doctors/{id}/slots?date=2027-01-06"))!);
    }

    [Fact]
    public async Task Doctor_details_and_hours_can_be_changed()
    {
        var id = await Onboard(Doctor("Dr. Before"));
        var change = await _staff.PutAsJsonAsync($"/api/admin/doctors/{id}", Doctor("Dr. After", city: null, end: "11:00:00"));
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        var doctor = Assert.Single(await PublicDoctors(), d => d.Id == id);
        Assert.Equal(("Dr. After", (int?)null), (doctor.Name, doctor.LocationId));
        Assert.Equal(2, (await _public.GetFromJsonAsync<List<SlotResponse>>($"/api/doctors/{id}/slots?date=2027-01-05"))!.Count);
    }

    [Fact]
    public async Task Invalid_doctor_details_are_rejected()
    {
        foreach (var bad in new[]
        {
            Doctor(""), Doctor("Dr. Backwards", start: "12:00:00", end: "10:00:00"), Doctor("Dr. Short", end: "10:10:00"),
            new { name = "Dr. Idle", department = "ENT", specialty = "ENT", slotMinutes = 15, days = Array.Empty<string>(), sessions = Array.Empty<object>() },
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await _staff.PostAsJsonAsync("/api/admin/doctors", bad)).StatusCode);
    }

    [Fact]
    public async Task Offboarding_hides_the_doctor_cancels_bookings_and_can_be_undone()
    {
        var id = await Onboard(Doctor("Dr. Leaving", city: "Etawah"));
        await WalkIn(id, TenAm(11), "Told Patient", "told@example.com");

        await _staff.PostAsJsonAsync($"/api/admin/doctors/{id}/offboard", new { cancelAppointments = true });
        Assert.DoesNotContain(await PublicDoctors(), d => d.Id == id);
        Assert.DoesNotContain("Etawah", await PublicCities());
        Assert.Equal(HttpStatusCode.NotFound, (await WalkIn(id, TenAm(12), "Too Late")).StatusCode);
        Assert.Equal(AppointmentStatus.Cancelled, Assert.Single(await Bookings(), b => b.PatientName == "Told Patient").Status);
        await factory.SendDueEmailsAsync();
        Assert.StartsWith("Appointment cancelled", Assert.Single(factory.Emails.Sent, e => e.To == "told@example.com").Subject);

        await _staff.PostAsync($"/api/admin/doctors/{id}/onboard", null);
        Assert.Contains(await PublicDoctors(), d => d.Id == id);
    }

    [Fact]
    public async Task Offboarding_can_keep_existing_bookings()
    {
        var id = await Onboard(Doctor("Dr. Finishing"));
        await WalkIn(id, TenAm(11), "Kept Patient");
        await _staff.PostAsJsonAsync($"/api/admin/doctors/{id}/offboard", new { cancelAppointments = false });
        Assert.Equal(AppointmentStatus.Confirmed, Assert.Single(await Bookings(), b => b.PatientName == "Kept Patient").Status);
    }

    [Fact]
    public async Task Walk_in_needs_no_email_records_who_added_it_and_takes_the_slot()
    {
        var id = await Onboard(Doctor("Dr. Walk In"));
        Assert.Equal(HttpStatusCode.Created, (await WalkIn(id, TenAm(12), "Desk Patient")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await WalkIn(id, TenAm(12), "Second Patient")).StatusCode);

        var booking = Assert.Single(await Bookings(), b => b.PatientName == "Desk Patient");
        Assert.Equal(("desk", null, VisitType.InPerson), (booking.AddedBy, booking.PatientEmail, booking.VisitType));
        Assert.Equal(HttpStatusCode.NoContent, (await _staff.PostAsync($"/api/admin/appointments/{booking.Id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Staff_can_use_the_slot_in_progress_but_patients_cannot()
    {
        var id = await Onboard(Doctor("Dr. Now"));
        factory.Clock.Now = TenAm(5).AddMinutes(10);
        await InitializeAsync(); // the earlier login has expired by then
        var online = await _public.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = id, startUtc = TenAm(5), visitType = "InPerson", patientName = "Online Patient",
            patientEmail = "late@example.com", patientPhone = "9876543210",
        });
        Assert.Equal(HttpStatusCode.Conflict, online.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await WalkIn(id, TenAm(5), "At The Desk")).StatusCode);
    }

    [Fact]
    public async Task Patient_who_did_not_come_can_be_deleted_but_an_upcoming_one_cannot()
    {
        var id = await Onboard(Doctor("Dr. Waiting"));
        await WalkIn(id, TenAm(18), "No Show", "noshow@example.com");
        var booking = Assert.Single(await Bookings(), b => b.PatientName == "No Show");
        var url = $"/api/admin/appointments/{booking.Id}";

        Assert.Equal(HttpStatusCode.Conflict, (await _staff.DeleteAsync(url)).StatusCode);
        factory.Clock.Now = TenAm(18).AddMinutes(1);
        await InitializeAsync(); // the earlier login has expired by then
        Assert.Equal(HttpStatusCode.NoContent, (await _staff.DeleteAsync(url)).StatusCode);
        Assert.DoesNotContain(await Bookings(), b => b.Id == booking.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await _staff.DeleteAsync(url)).StatusCode);
    }
}
