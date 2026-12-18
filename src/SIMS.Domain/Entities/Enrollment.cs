using SIMS.Domain.Exceptions;

namespace SIMS.Domain.Entities;

/// <summary>
/// The link between a Student and a Course. It is owned by the Course (composition):
/// deleting a course deletes its enrolments. It also carries the grade (0-10).
/// </summary>
public sealed class Enrollment
{
    public string EnrollmentId { get; }
    public string StudentId { get; }
    public string CourseCode { get; }
    public DateOnly EnrolledOn { get; }
    public decimal? Grade { get; private set; }

    public Enrollment(string enrollmentId, string studentId, string courseCode, DateOnly enrolledOn, decimal? grade = null)
    {
        EnrollmentId = enrollmentId;
        StudentId = studentId;
        CourseCode = courseCode;
        EnrolledOn = enrolledOn;
        Grade = grade;
    }

    /// <summary>The only place where the grade range and rounding are checked.</summary>
    public void AssignGrade(decimal grade)
    {
        if (grade < 0m || grade > 10m) throw new DomainException("Grade must be between 0 and 10.");
        Grade = Math.Round(grade, 1, MidpointRounding.AwayFromZero);
    }
}
