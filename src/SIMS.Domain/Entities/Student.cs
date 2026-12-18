using System.Text.RegularExpressions;
using SIMS.Domain.Exceptions;

namespace SIMS.Domain.Entities;

/// <summary>
/// A student. Every rule about what a valid student is lives in the constructor,
/// so an invalid Student object can never exist (TC03).
/// </summary>
public sealed class Student
{
    private static readonly Regex IdPattern = new(@"^[A-Za-z]{1,4}\d{1,10}$", RegexOptions.Compiled);
    private static readonly Regex EmailPattern = new(@"^[^@\s,]+@[^@\s,]+\.[^@\s,]+$", RegexOptions.Compiled);

    public string StudentId { get; }
    public string FullName { get; }
    public DateOnly DateOfBirth { get; }
    public string Programme { get; }
    public string Email { get; }
    public StudentStatus Status { get; }

    public Student(string studentId, string fullName, DateOnly dateOfBirth, string programme,
                   string email, StudentStatus status = StudentStatus.Active)
    {
        studentId = (studentId ?? "").Trim();
        if (!IsValidId(studentId))
            throw new DomainException("Student ID must be letters followed by digits (for example BC00522).");

        fullName = (fullName ?? "").Trim();
        if (fullName.Length == 0) throw new DomainException("Full name is required.");
        if (fullName.Length > 100) throw new DomainException("Full name must not be longer than 100 characters.");

        email = (email ?? "").Trim();
        if (!EmailPattern.IsMatch(email)) throw new DomainException("A valid e-mail is required.");

        if (dateOfBirth > DateOnly.FromDateTime(DateTime.Today))
            throw new DomainException("Date of birth cannot be in the future.");
        if (dateOfBirth.Year < 1900)
            throw new DomainException("Date of birth is not valid.");

        programme = (programme ?? "").Trim();
        if (programme.Length == 0) throw new DomainException("Programme is required.");

        StudentId = studentId;
        FullName = fullName;
        DateOfBirth = dateOfBirth;
        Programme = programme;
        Email = email;
        Status = status;
    }

    public static bool IsValidId(string? id) => id is not null && IdPattern.IsMatch(id);
}
