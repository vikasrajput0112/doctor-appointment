using Microsoft.EntityFrameworkCore;

namespace DoctorAppointment.Api.Data;

/// <summary>Sample cities and doctors for local development. Never runs outside Development.</summary>
public static class DemoData
{
    private static readonly string[] Cities =
    [
        "Lucknow", "Kanpur", "Varanasi", "Agra", "Prayagraj",
        "Meerut", "Ghaziabad", "Noida", "Gorakhpur", "Bareilly",
    ];

    // Two doctors per city, in this order: the first two in Lucknow, the next two in Kanpur, and so on.
    private static readonly (string Name, string Department, string Specialty)[] Doctors =
    [
        ("Aarav Sharma", "General Medicine", "Physician"),
        ("Priya Verma", "Gynaecology & Obstetrics", "Gynaecologist"),
        ("Rohit Singh", "Orthopaedics", "Orthopaedic Surgeon"),
        ("Neha Gupta", "Dentistry", "Dentist"),
        ("Amit Mishra", "Cardiology", "Cardiologist"),
        ("Pooja Srivastava", "Paediatrics", "Paediatrician"),
        ("Vikas Yadav", "Neurology", "Neurologist"),
        ("Anjali Tiwari", "Dermatology", "Dermatologist"),
        ("Sandeep Pandey", "ENT", "ENT Specialist"),
        ("Kavita Agarwal", "Ophthalmology", "Eye Specialist"),
        ("Rahul Chauhan", "General Surgery", "General Surgeon"),
        ("Sneha Saxena", "Psychiatry", "Psychiatrist"),
        ("Manish Dubey", "Urology", "Urologist"),
        ("Ritu Jain", "Endocrinology", "Endocrinologist"),
        ("Deepak Maurya", "Gastroenterology", "Gastroenterologist"),
        ("Shalini Rastogi", "Oncology", "Oncologist"),
        ("Mohd. Imran Khan", "Nephrology", "Nephrologist"),
        ("Farheen Ansari", "Pulmonology", "Chest Specialist"),
        ("Harpreet Kaur", "Physiotherapy", "Physiotherapist"),
        ("Alok Tripathi", "Radiology", "Radiologist"),
    ];

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Locations.AnyAsync()) return;

        // Hide the single doctor from the first version, but keep existing bookings with them.
        foreach (var old in await db.Doctors.Where(d => d.Name == "Dr. Demo Sharma").ToListAsync())
            old.IsActive = false;

        var locations = Cities.Select(name => new Location { Name = name }).ToList();
        db.Locations.AddRange(locations);

        for (var i = 0; i < Doctors.Length; i++)
        {
            var (name, department, specialty) = Doctors[i];
            var doctor = new Doctor
            {
                Name = $"Dr. {name}", Department = department, Specialty = specialty, Location = locations[i / 2],
            };
            foreach (var day in Enum.GetValues<DayOfWeek>().Where(d => d != DayOfWeek.Sunday))
            {
                doctor.Schedules.Add(new() { DayOfWeek = day, StartTime = new(10, 0), EndTime = new(13, 0) });
                doctor.Schedules.Add(new() { DayOfWeek = day, StartTime = new(17, 0), EndTime = new(20, 0) });
            }
            db.Doctors.Add(doctor);
        }
        await db.SaveChangesAsync();
    }
}
