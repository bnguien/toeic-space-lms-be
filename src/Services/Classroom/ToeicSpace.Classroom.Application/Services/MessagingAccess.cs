using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Services;

/// <summary>
/// Who may message whom. Only the JWT identity (<see cref="ClassroomActor"/>) is trusted: a teacher may message students
/// actively enrolled in a class they currently teach, a student may message the current teachers of their classes.
/// Admins and every other pair are refused. Reading an existing conversation only requires being a participant.
/// </summary>
public sealed class MessagingAccess(IMessagingRepository messaging)
{
    public static ClassRuleException Forbidden() => new("forbidden_message", "You cannot message this user.", 403);
    public static ClassRuleException Missing() => new("conversation_not_found", "Conversation not found.", 404);

    /// <summary>True for a teacher, false for a student. Anyone else (Admin only, no role) is refused.</summary>
    public static bool AsTeacher(ClassroomActor actor)
    {
        if (actor.UserId == Guid.Empty) throw Forbidden();
        if (actor.IsTeacher) return true;
        if (actor.IsUser) return false;
        throw Forbidden();
    }

    public static string RoleOf(ClassroomActor actor) =>
        AsTeacher(actor) ? ConversationParticipant.TeacherRole : ConversationParticipant.StudentRole;

    public async Task EnsurePairAsync(ClassroomActor actor, Guid otherUserId, CancellationToken ct)
    {
        var teacher = AsTeacher(actor);
        if (otherUserId == Guid.Empty || otherUserId == actor.UserId) throw Forbidden();
        var allowed = teacher
            ? await messaging.CanPairAsync(actor.UserId, otherUserId, ct)
            : await messaging.CanPairAsync(otherUserId, actor.UserId, ct);
        if (!allowed) throw Forbidden();
    }

    public async Task<Conversation> RequireConversationAsync(Guid conversationId, ClassroomActor actor, CancellationToken ct)
    {
        AsTeacher(actor);
        return await messaging.FindForParticipantAsync(conversationId, actor.UserId, ct) ?? throw Missing();
    }

    /// <summary>Plain text only: no control characters other than tab and line breaks.</summary>
    public static bool Plain(string? value) =>
        value == null || !value.Any(c => char.IsControl(c) && c is not ('\t' or '\r' or '\n'));
}
