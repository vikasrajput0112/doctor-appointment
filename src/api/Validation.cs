using System.ComponentModel.DataAnnotations;

namespace DoctorAppointment.Api;

public static class Validation
{
    /// <summary>Returns a 400 response listing the problems, or null if the request is valid.</summary>
    public static IResult? Check(object request)
    {
        var errors = new List<ValidationResult>();
        if (Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
            return null;
        return Results.ValidationProblem(errors
            .GroupBy(e => e.MemberNames.FirstOrDefault() ?? "")
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage ?? "Invalid value.").ToArray()));
    }
}
