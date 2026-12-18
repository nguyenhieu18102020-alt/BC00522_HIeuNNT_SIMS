using SIMS.Domain.Entities;

namespace SIMS.Application.Observers;

/// <summary>Observer: told after every successful enrolment. New reactions are new classes.</summary>
public interface IEnrollmentObserver
{
    void OnStudentEnrolled(Enrollment enrollment, Student student, Course course);
}
