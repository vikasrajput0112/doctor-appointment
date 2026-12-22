namespace DoctorAppointment.Api;

public class ClinicOptions
{
    public string Name { get; set; } = "";
    public string TimeZone { get; set; } = "Asia/Kolkata";
    public int MaxDaysAhead { get; set; } = 60;
    public int ReminderHoursBefore { get; set; } = 24;

    /// <summary>Public address of the website, used for the manage-booking link in emails.</summary>
    public string WebsiteUrl { get; set; } = "";

    public TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(TimeZone);

    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
}
