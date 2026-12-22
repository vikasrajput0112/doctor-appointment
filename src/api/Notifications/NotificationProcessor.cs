using System.Globalization;
using DoctorAppointment.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DoctorAppointment.Api.Notifications;

/// <summary>Sends emails that are due and retries failures, up to <see cref="MaxAttempts"/> times.</summary>
public class NotificationProcessor(
    AppDbContext db, IEmailSender sender, IOptions<ClinicOptions> options, TimeProvider clock,
    ILogger<NotificationProcessor> log)
{
    public const int MaxAttempts = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

    public async Task SendDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await db.Notifications.AsNoTracking()
            .Include(n => n.Appointment!).ThenInclude(a => a.Doctor)
            .Include(n => n.Appointment!).ThenInclude(a => a.Location)
            .Where(n => n.SentUtc == null && n.NextAttemptUtc <= now && n.Attempts < MaxAttempts)
            .OrderBy(n => n.NextAttemptUtc)
            .Take(50)
            .ToListAsync(ct);

        foreach (var item in due)
        {
            // Claim the row first. If another server instance claimed it already, no row matches and we skip it.
            var retryAt = clock.GetUtcNow().UtcDateTime + RetryDelay;
            var claimed = await db.Notifications
                .Where(n => n.Id == item.Id && n.SentUtc == null && n.Attempts == item.Attempts)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(n => n.Attempts, item.Attempts + 1)
                    .SetProperty(n => n.NextAttemptUtc, retryAt), ct);
            if (claimed == 0) continue;

            try
            {
                var (subject, body) = Compose(item);
                await sender.SendAsync(item.Appointment!.PatientEmail!, subject, body, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "Notification {Id} failed on attempt {Attempt}", item.Id, item.Attempts + 1);
                var error = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                await db.Notifications.Where(n => n.Id == item.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.LastError, error), ct);
                continue;
            }

            var sentAt = clock.GetUtcNow().UtcDateTime;
            await db.Notifications.Where(n => n.Id == item.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.SentUtc, (DateTime?)sentAt), ct);
        }
    }

    private (string Subject, string Body) Compose(Notification item)
    {
        var clinic = options.Value;
        var a = item.Appointment!;
        var when = clinic.ToLocal(a.StartTimeUtc).ToString("dddd, d MMMM yyyy 'at' h:mm tt", CultureInfo.InvariantCulture);
        var link = $"{clinic.WebsiteUrl.TrimEnd('/')}/#/booking/{a.AccessToken}";

        var visit = a.VisitType == VisitType.Online
            ? "This is an online consultation. We will contact you with the details for joining."
            : $"This is an in-person visit{(a.Location is { } place ? $" at our {place.Name} hospital" : "")}.";

        var (subject, text) = item.Type switch
        {
            NotificationType.Confirmation => ("Appointment confirmed",
                $"Your appointment with {a.Doctor!.Name} is confirmed for {when}.\n{visit}\n\nView or cancel it here:\n{link}"),
            NotificationType.Reminder => ("Appointment reminder",
                $"This is a reminder of your appointment with {a.Doctor!.Name} on {when}.\n{visit}\n\nView or cancel it here:\n{link}"),
            NotificationType.Cancellation => ("Appointment cancelled",
                $"Your appointment with {a.Doctor!.Name} on {when} has been cancelled."),
            _ => throw new InvalidOperationException($"Unknown notification type {item.Type}."),
        };
        return ($"{subject} - {clinic.Name}", $"Dear {a.PatientName},\n\n{text}\n\n{clinic.Name}\n");
    }
}

/// <summary>Runs the processor in the background while the API is running.</summary>
public class NotificationWorker(IServiceScopeFactory scopes, ILogger<NotificationWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<NotificationProcessor>().SendDueAsync(ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    log.LogError(ex, "Notification run failed; it will be tried again");
                }
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }
}
