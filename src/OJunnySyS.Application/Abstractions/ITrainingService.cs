using OJunnySyS.Domain.Education;

namespace OJunnySyS.Application.Abstractions;

public sealed record TrainingCustomer(Guid Id, string Name, bool Active);
public sealed record TrainingBoard(IReadOnlyList<TrainingCourse> Courses, IReadOnlyList<TrainingCohort> Cohorts,
    IReadOnlyList<TrainingCustomer> Customers, IReadOnlyList<TrainingEnrollment> Enrollments, DateOnly Today);

public interface ITrainingService
{
    Task<TrainingBoard> LoadAsync();
    Task<Guid> AddCourseAsync(string title);
    Task<Guid> AddCohortAsync(Guid courseId, string name, DateOnly start, DateOnly end, int capacity);
    Task<bool> EnrollAsync(Guid cohortId, Guid customerId, bool confirmed);
}
