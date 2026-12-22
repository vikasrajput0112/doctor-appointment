using System.ComponentModel.DataAnnotations;
using DoctorAppointment.Api.Data;

namespace DoctorAppointment.Api.Booking;

public class BookingRequest
{
    [Range(1, int.MaxValue)]
    public int DoctorId { get; set; }

    [Required]
    public DateTimeOffset? StartUtc { get; set; }

    [Required, EnumDataType(typeof(VisitType))]
    public VisitType? VisitType { get; set; }

    [Required, StringLength(100, MinimumLength = 2)]
    public string PatientName { get; set; } = "";

    [Required, EmailAddress, StringLength(254)]
    public string PatientEmail { get; set; } = "";

    [Required, RegularExpression(@"^\+?[0-9][0-9 \-]{8,18}$", ErrorMessage = "Enter a valid phone number.")]
    public string PatientPhone { get; set; } = "";
}

public record ClinicResponse(string Name, string TimeZone, DateOnly Today, int MaxDaysAhead);
/// <summary>Says only whether a time is taken, never by whom.</summary>
public record SlotResponse(DateTime StartUtc, bool Available);

public record LocationResponse(int Id, string Name);
public record DoctorResponse(
    int Id, string Name, string Department, string Specialty, int? LocationId, int SlotMinutes);

public record AppointmentResponse(
    string Token, string DoctorName, string Specialty, DateTime StartUtc, DateTime EndUtc,
    string Status, string PatientName, VisitType VisitType, string? Location)
{
    public static AppointmentResponse From(Appointment a) => new(
        a.AccessToken, a.Doctor!.Name, a.Doctor.Specialty, a.StartTimeUtc, a.EndTimeUtc,
        a.Status.ToString(), a.PatientName, a.VisitType, a.Location?.Name);
}
