using System.Text.Json.Serialization;
using Azure.Communication.Email;
using Azure.Identity;
using DoctorAppointment.Api;
using DoctorAppointment.Api.Booking;
using DoctorAppointment.Api.Data;
using DoctorAppointment.Api.Notifications;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<ClinicOptions>(config.GetSection("Clinic"));
builder.Services.AddDbContext<AppDbContext>((sp, o) => o.UseSqlServer(
    sp.GetRequiredService<IConfiguration>().GetConnectionString("Default"),
    sql => sql.EnableRetryOnFailure()));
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

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DemoData.SeedAsync(db);
}

app.MapHealthChecks("/health");
app.MapBookingEndpoints();
app.Run();

public partial class Program;
