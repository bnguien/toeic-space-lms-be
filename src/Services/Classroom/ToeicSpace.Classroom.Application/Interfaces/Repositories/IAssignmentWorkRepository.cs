using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IAssignmentWorkRepository
{
    Task<IReadOnlyList<AssignmentFile>> ListInstructionFilesAsync(Guid assignmentId, CancellationToken ct);
    Task<AssignmentFile?> FindFileAsync(Guid assignmentId, Guid fileId, bool tracking, CancellationToken ct);
    Task<IReadOnlyList<AssignmentFile>> FindPendingFilesAsync(Guid assignmentId, Guid studentId, Guid[] fileIds, CancellationToken ct);
    Task<IReadOnlyList<AssignmentFile>> ListPendingFilesAsync(Guid assignmentId, Guid studentId, CancellationToken ct);
    Task<int> CountPendingFilesAsync(Guid assignmentId, Guid studentId, CancellationToken ct);
    Task<IReadOnlyList<AssignmentSubmission>> ListVersionsAsync(Guid assignmentId, Guid studentId, CancellationToken ct);
    Task<IReadOnlySet<Guid>> FindSubmittersAsync(Guid[] assignmentIds, Guid studentId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, (int Count, DateTime Last, bool Late, Guid LatestId, bool LatestIsGraded)>> SummarizeAsync(Guid assignmentId, Guid[] studentIds, CancellationToken ct);
    Task<bool> HasSubmissionsAsync(Guid assignmentId, CancellationToken ct);
    Task<AssignmentSubmission?> FindSubmissionAsync(Guid assignmentId, Guid studentId, Guid submissionId, CancellationToken ct);
    Task<AssignmentStudentResult?> FindResultAsync(Guid assignmentId, Guid studentId, bool tracking, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, Guid>> ListEffectiveAsync(Guid assignmentId, Guid[] studentIds, CancellationToken ct);
    Task<bool> HasGradesAsync(Guid assignmentId, CancellationToken ct);
    Task<AssignmentSubmission?> FindPublishedEffectiveAsync(Guid classId, Guid assignmentId, Guid studentId, CancellationToken ct);
    Task<AssignmentStudentResult?> FindVisibleFeedbackAsync(Guid classId, Guid assignmentId, Guid studentId, CancellationToken ct);
    void AddResult(AssignmentStudentResult result);
    void AddFile(AssignmentFile file);
    void AddSubmission(AssignmentSubmission submission);
}
