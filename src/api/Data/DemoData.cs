using Microsoft.EntityFrameworkCore;

namespace DoctorAppointment.Api.Data;

/// <summary>One sample doctor for local development. Never runs outside Development.</summary>
public static class DemoData
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Doctors.AnyAsync()) return;

        var doctor = new Doctor { Name = "Dr. Demo Sharma", Specialty = "General Physician", SlotMinutes = 15 };
        foreach (var day in Enum.GetValues<DayOfWeek>().Where(d => d != DayOfWeek.Sunday))
        {
            doctor.Schedules.Add(new() { DayOfWeek = day, StartTime = new(10, 0), EndTime = new(13, 0) });
            doctor.Schedules.Add(new() { DayOfWeek = day, StartTime = new(17, 0), EndTime = new(20, 0) });
        }
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync();
    }
}
