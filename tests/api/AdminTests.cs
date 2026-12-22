using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DoctorAppointment.Api.Admin;
using DoctorAppointment.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DoctorAppointment.Api.Tests;

public class AdminTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private const string Password = "test-only-password";
    private readonly HttpClient _client = factory.CreateClient();

    public void Dispose() => factory.Clock.Now = TestClock.Start;

    private async Task AddAdmin(string name, string password = Password)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AdminAccounts>().SetPasswordAsync(name, password);
    }

    private async Task<HttpStatusCode> Login(string? username, string? password) =>
        (await _client.PostAsJsonAsync("/api/admin/login", new { username, password })).StatusCode;

    private const string List = "/api/admin/appointments?from=2027-01-04&to=2027-01-31";

    [Fact]
    public async Task Bookings_are_hidden_without_login()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(List)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/admin/me")).StatusCode);
    }

    [Fact]
    public async Task Admin_sees_bookings_after_login_and_not_after_logout()
    {
        await AddAdmin("viewer");
        var booked = await _client.PostAsJsonAsync("/api/appointments", new
        {
            doctorId = 1, startUtc = new DateTimeOffset(2027, 1, 5, 4, 30, 0, TimeSpan.Zero), visitType = "Online",
            patientName = "Asha", patientEmail = "asha@example.com", patientPhone = "9876543210",
        });
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);

        Assert.Equal(HttpStatusCode.OK, await Login("Viewer", Password)); // user id ignores upper/lower case
        var response = await _client.GetAsync(List);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        var row = Assert.Single(JsonSerializer.Deserialize<List<AdminAppointmentResponse>>(json, options)!);
        Assert.Equal(("Asha", "9876543210", VisitType.Online), (row.PatientName, row.PatientPhone, row.VisitType));

        Assert.Equal("[]", await _client.GetStringAsync("/api/admin/appointments?from=2027-01-06&to=2027-01-31"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.GetAsync("/api/admin/appointments?from=2020-01-01&to=2027-01-31")).StatusCode);

        await _client.PostAsync("/api/admin/logout", null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(List)).StatusCode);
    }

    [Fact]
    public async Task Wrong_details_are_rejected()
    {
        await AddAdmin("careful");
        Assert.Equal(HttpStatusCode.Unauthorized, await Login("careful", "wrong"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Login("careful", Password.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.Unauthorized, await Login("nobody", Password));
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(null, null));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(List)).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_fifteen_minutes()
    {
        await AddAdmin("locked");
        for (var i = 0; i < 5; i++) await Login("locked", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, await Login("locked", Password));

        factory.Clock.Now = TestClock.Start.AddMinutes(16);
        Assert.Equal(HttpStatusCode.OK, await Login("locked", Password));
    }

    [Fact]
    public async Task Password_is_stored_only_as_a_hash_and_can_be_changed()
    {
        await AddAdmin("changer");
        await factory.WithDbAsync(async db => Assert.DoesNotContain(
            Password, (await db.AdminUsers.SingleAsync(u => u.Username == "changer")).PasswordHash));

        await AddAdmin("changer", "another-password");
        Assert.Equal(HttpStatusCode.Unauthorized, await Login("changer", Password));
        Assert.Equal(HttpStatusCode.OK, await Login("changer", "another-password"));
    }
}
