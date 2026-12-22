using System.Text.Json.Serialization;
using Azure.Communication.Email;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using DoctorAppointment.Api;
using DoctorAppointment.Api.Admin;
using DoctorAppointment.Api.Booking;
using DoctorAppointment.Api.Data;
using DoctorAppointment.Api.Notifications;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

if (config["APPLICATIONINSIGHTS_CONNECTION_STRING"] is { Length: > 0 })
    builder.Services.AddOpenTelemetry().UseAzureMonitor();

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<ClinicOptions>(config.GetSection("Clinic"));
builder.Services.AddDbContext<AppDbContext>((sp, o) => o.UseSqlServer(
    sp.GetRequiredService<IConfiguration>().GetConnectionString("Default"),
    sql => sql.EnableRetryOnFailure()));
builder.Services.AddScoped<AdminAccounts>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "admin";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict; // other websites cannot make requests as the admin
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = false;
    // This is an API: answer "not signed in" instead of redirecting to a login page.
    o.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<NotificationProcessor>();
builder.Services.AddHostedService<NotificationWorker>();

if (config["Email:AcsEndpoint"] is { Length: > 0 } endpoint)
{
    var from = config["Email:SenderAddress"] is { Length: > 0 } s
        ? s : throw new InvalidOperationException("Email:SenderAddress is required with Email:AcsEndpoint.");
    builder.Services.AddSingleton<IEmailSender>(
        new AcsEmailSender(new EmailClient(new Uri(endpoint), new DefaultAzureCredential()), from));
}
else if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IEmailSender, FileEmailSender>();
}
else
{
    // Fail at startup rather than accept bookings whose confirmations would never be sent.
    throw new InvalidOperationException("Email:AcsEndpoint must be configured outside Development.");
}

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Unreadable requests are the caller's mistake (4xx), not a server error.
    StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : 500,
});
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment()) app.UseHsts();

var addingAdmin = args is ["add-admin", _, ..];
if (app.Environment.IsDevelopment() || config.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    // add-admin is also used from a developer's computer against the live database, which must not get sample doctors.
    if (app.Environment.IsDevelopment() && !addingAdmin) await DemoData.SeedAsync(db);
}

if (addingAdmin)
{
    Environment.ExitCode = await AddAdminCommand.RunAsync(app.Services, args[1]);
    return;
}

app.UseWebsite();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");
app.MapBookingEndpoints();
app.MapAdminEndpoints();
app.Run();

public partial class Program;
