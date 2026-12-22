namespace DoctorAppointment.Api.Data;

/// <summary>A city where the hospital has a branch.</summary>
public class Location
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class Doctor
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Department { get; set; }
    public required string Specialty { get; set; }

    /// <summary>Where the doctor sees patients in person. Null means online consultations only.</summary>
    public int? LocationId { get; set; }
    public Location? Location { get; set; }

    public int SlotMinutes { get; set; } = 15;
    public bool IsActive { get; set; } = true;
    public List<DoctorSchedule> Schedules { get; set; } = [];
    public List<DoctorLeave> Leaves { get; set; } = [];
}

/// <summary>A weekly working period in clinic local time. A doctor can have several per day.</summary>
public class DoctorSchedule
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}

/// <summary>Whole days off, both dates included.</summary>
public class DoctorLeave
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public enum AppointmentStatus { Confirmed, Cancelled }

public enum VisitType { InPerson, Online }

public class Appointment
{
    public Guid Id { get; set; }

    /// <summary>Secret given only to the patient. Whoever holds it can view or cancel the booking.</summary>
    public required string AccessToken { get; set; }

    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }
    public VisitType VisitType { get; set; }

    /// <summary>Branch to visit, kept as booked even if the doctor moves later. Null for online.</summary>
    public int? LocationId { get; set; }
    public Location? Location { get; set; }

    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }
    public AppointmentStatus Status { get; set; }
    public required string PatientName { get; set; }

    /// <summary>Always given for online bookings. Optional for walk-in patients, who then get no emails.</summary>
    public string? PatientEmail { get; set; }

    public required string PatientPhone { get; set; }
    public DateTime CreatedUtc { get; set; }

    /// <summary>The admin who registered a walk-in patient. Null when the patient booked on the website.</summary>
    public string? AddedBy { get; set; }

    public List<Notification> Notifications { get; set; } = [];
}

/// <summary>Hospital staff who can see all bookings.</summary>
public class AdminUser
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string PasswordHash { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
}

public enum NotificationType { Confirmation, Reminder, Cancellation }

/// <summary>An email to send. Saved in the same transaction as the booking so it cannot get lost.</summary>
public class Notification
{
    public long Id { get; set; }
    public Guid AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }
    public NotificationType Type { get; set; }
    public DateTime NextAttemptUtc { get; set; }
    public DateTime? SentUtc { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
