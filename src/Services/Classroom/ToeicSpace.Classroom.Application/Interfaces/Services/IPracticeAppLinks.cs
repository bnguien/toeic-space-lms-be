using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

/// <summary>Where a student takes a test or practice set: a relative LMS path, or a separate practice app.</summary>
public interface IPracticeAppLinks
{
    /// <exception cref="ToeicSpace.Classroom.Domain.Exceptions.ClassRuleException">503 when a configured practice app URL is invalid.</exception>
    string Launch(AssignmentKind kind, Guid sourceId);
}
