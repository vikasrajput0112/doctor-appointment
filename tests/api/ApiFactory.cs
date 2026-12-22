using System.Collections.Concurrent;
using DoctorAppointment.Api.Data;
using DoctorAppointment.Api.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DoctorAppointment.Api.Tests;

/// <summary>Runs the real API against a temporary SQL Server database that is deleted afterwards.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _database = $"DoctorAppointment_Test_{Guid.NewGuid():N}";
    public TestClock Clock { get; } = new();
    public TestEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // CI sets TEST_SQL_CONNECTION; on a developer machine LocalDB is used.
        var server = Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION")
            ?? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";
        var connection = new SqlConnectionStringBuilder(server) { InitialCatalog = _database }.ConnectionString;

        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:Default"] = connection }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IHostedService>(); // tests trigger sending themselves
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IEmailSender>(Emails);
        });
    }

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task SendDueEmailsAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotificationProcessor>().SendDueAsync(default);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await WithDbAsync(async db =>
        {
            // Never delete anything but the temporary database.
            if (db.Database.GetDbConnection().Database == _database) await db.Database.EnsureDeletedAsync();
        });
        await DisposeAsync();
    }
}

public class TestClock : TimeProvider
{
    /// <summary>Monday 4 January 2027, 08:30 in India.</summary>
    public static readonly DateTimeOffset Start = new(2027, 1, 4, 3, 0, 0, TimeSpan.Zero);
    public DateTimeOffset Now { get; set; } = Start;
    public override DateTimeOffset GetUtcNow() => Now;
}

public class TestEmailSender : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();
    public bool Fail { get; set; }

    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        if (Fail) throw new InvalidOperationException("Mail server is down");
        Sent.Enqueue((to, subject, body));
        return Task.CompletedTask;
    }
}
