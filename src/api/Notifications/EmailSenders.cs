using Azure;
using Azure.Communication.Email;

namespace DoctorAppointment.Api.Notifications;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

/// <summary>Local development: writes each email to a text file instead of sending it.</summary>
public class FileEmailSender(IHostEnvironment env, ILogger<FileEmailSender> log) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var folder = Path.Combine(env.ContentRootPath, "sent-emails");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(file, $"To: {to}\nSubject: {subject}\n\n{body}", ct);
        log.LogInformation("Development email written to {File}", file);
    }
}

/// <summary>Azure Communication Services, signed in with the app's managed identity.</summary>
public class AcsEmailSender(EmailClient client, string senderAddress) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var message = new EmailMessage(senderAddress, to, new EmailContent(subject) { PlainText = body });
        var result = await client.SendAsync(WaitUntil.Completed, message, ct);
        if (result.Value.Status != EmailSendStatus.Succeeded)
            throw new InvalidOperationException($"Email send finished with status {result.Value.Status}.");
    }
}
