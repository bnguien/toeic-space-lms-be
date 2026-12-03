using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Services;

/// <summary>Per-class authorization shared by features that live inside a class (assignments, ...).</summary>
public sealed class ClassAccessService(IClassRepository classes, IEnrollmentRepository enrollments)
{
    /// <summary>Admin, or the class's current teacher. Deleted classes are hidden.</summary>
    public async Task<Class> EnsureStaffAsync(Guid classId, Guid actorId, bool isAdmin, CancellationToken ct)
    {
        var entity = await classes.GetDetailAsync(classId, ct);
        if (entity is null || entity.Status == ClassStatus.Deleted) throw ClassRuleException.NotFound();
        if (!isAdmin && !entity.Instructors.Any(x => x.TeacherId == actorId && x.UnassignedAt == null))
            throw new ClassRuleException("forbidden_class", "You are not assigned to this class.", 403);
        return entity;
    }

    /// <summary>Staff access that also requires a class that can still change (Draft or Active).</summary>
    public async Task<Class> EnsureEditableAsync(Guid classId, Guid actorId, bool isAdmin, CancellationToken ct)
    {
        var entity = await EnsureStaffAsync(classId, actorId, isAdmin, ct);
        if (!entity.CanEdit()) throw ClassRuleException.InvalidState();
        return entity;
    }

    /// <summary>A student with an active enrollment. Anyone else gets 404, so class ids are not disclosed.</summary>
    public async Task EnsureStudentAsync(Guid classId, Guid studentId, CancellationToken ct)
    {
        if (!await enrollments.HasActiveAsync(classId, studentId, ct)) throw ClassRuleException.NotFound();
    }
}
