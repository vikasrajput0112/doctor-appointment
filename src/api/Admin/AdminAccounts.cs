using DoctorAppointment.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DoctorAppointment.Api.Admin;

/// <summary>Checks admin passwords. Only a one-way hash is stored, never the password itself.</summary>
public class AdminAccounts(AppDbContext db, TimeProvider clock)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private static readonly PasswordHasher<AdminUser> Hasher = new();
    private static readonly AdminUser Nobody = new() { Username = "", PasswordHash = "" };
    private static readonly string DummyHash = Hasher.HashPassword(Nobody, Guid.NewGuid().ToString());

    /// <summary>Returns the admin, or null if the details are wrong or the account is locked.</summary>
    public async Task<AdminUser?> SignInAsync(string username, string password, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var name = username.Trim();
        var user = await db.AdminUsers.AsNoTracking().SingleOrDefaultAsync(u => u.Username == name, ct);

        // Always do the slow hash check, so response time does not reveal which user ids exist.
        var valid = Hasher.VerifyHashedPassword(user ?? Nobody, user?.PasswordHash ?? DummyHash, password)
            != PasswordVerificationResult.Failed;
        if (user is null || user.LockedUntilUtc > now) return null;

        var row = db.AdminUsers.Where(u => u.Id == user.Id);
        if (valid)
        {
            if (user.FailedAttempts > 0)
                await row.ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedAttempts, 0), ct);
            return user;
        }

        await row.ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedAttempts, u => u.FailedAttempts + 1), ct);
        await row.Where(u => u.FailedAttempts >= MaxFailedAttempts).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.FailedAttempts, 0)
            .SetProperty(u => u.LockedUntilUtc, (DateTime?)(now + LockDuration)), ct);
        return null;
    }

    /// <summary>Creates the admin, or changes the password and unlocks the account if it exists.</summary>
    public async Task SetPasswordAsync(string username, string password)
    {
        var name = username.Trim();
        if (name.Length is 0 or > 50) throw new ArgumentException("The user id must be 1 to 50 characters.");
        if (password.Length < 8) throw new ArgumentException("The password must be at least 8 characters.");

        var user = await db.AdminUsers.SingleOrDefaultAsync(u => u.Username == name);
        if (user is null) db.AdminUsers.Add(user = new() { Username = name, PasswordHash = "" });
        user.PasswordHash = Hasher.HashPassword(user, password);
        user.FailedAttempts = 0;
        user.LockedUntilUtc = null;
        await db.SaveChangesAsync();
    }
}
