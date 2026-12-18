using SIMS.Domain.Entities;

namespace SIMS.Domain.Interfaces;

// Contract notes (checked by the tests, LSP):
//  - GetById returns null (never throws) for an unknown identifier.
//  - Add rejects a duplicate identifier with InvalidOperationException.
//  - A read after Update returns the new value.

/// <summary>Read side of the student store (ISP): reports and faculty views depend on this only.</summary>
public interface IStudentReader
{
    Student? GetById(string studentId);
    IEnumerable<Student> GetAll();
    int Count();
}

/// <summary>Write side of the student store.</summary>
public interface IStudentWriter
{
    void Add(Student student);
    void AddRange(IReadOnlyCollection<Student> students);
    void Update(Student student);
    void Delete(string studentId);
}

public interface IStudentRepository : IStudentReader, IStudentWriter { }

public interface ICourseRepository
{
    Course? GetByCode(string courseCode);
    IEnumerable<Course> GetAll();
    int Count();
    void Add(Course course);
    void Update(Course course);
    void Delete(string courseCode);
}

public interface IEnrollmentRepository
{
    /// <summary>Returns a new unique enrolment id (E0000001, E0000002, ...).</summary>
    string NextId();
    Enrollment? GetById(string enrollmentId);
    Enrollment? Find(string studentId, string courseCode);
    IReadOnlyList<Enrollment> ByStudent(string studentId);
    IReadOnlyList<Enrollment> ByCourse(string courseCode);
    IEnumerable<Enrollment> GetAll();
    int Count();
    void Add(Enrollment enrollment);
    /// <summary>Persists a change made to an enrolment that was read from this repository (the grade).</summary>
    void Update(Enrollment enrollment);
    /// <summary>Deletes every enrolment of a course; returns how many were removed.</summary>
    int DeleteByCourse(string courseCode);
}

public interface IUserRepository
{
    User? GetByUsername(string username);
    void Add(User user);
    int Count();
}

public interface IFacultyRepository
{
    Faculty? GetByStaffId(string staffId);
    IEnumerable<Faculty> GetAll();
}

public interface IDepartmentRepository
{
    IEnumerable<Department> GetAll();
}
