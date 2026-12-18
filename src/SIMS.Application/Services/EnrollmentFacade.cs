using SIMS.Domain.Exceptions;

namespace SIMS.Application.Services;

public sealed record EnrollmentOutcome(bool Success, string Message);

/// <summary>Facade: one call for the controller; validation, saving and notification are hidden.</summary>
public class EnrollmentFacade
{
    private readonly EnrollmentService _service;

    public EnrollmentFacade(EnrollmentService service) => _service = service;

    public EnrollmentOutcome EnrollStudent(string studentId, string courseCode)
    {
        try
        {
            var e = _service.Enroll(studentId, courseCode);
            return new EnrollmentOutcome(true,
                $"Student {e.StudentId} was enrolled in {e.CourseCode} (enrollment {e.EnrollmentId}).");
        }
        catch (DomainException ex)
        {
            return new EnrollmentOutcome(false, ex.Message);
        }
    }
}
