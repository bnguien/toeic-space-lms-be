using System.ComponentModel.DataAnnotations;

namespace ToeicSpace.Identity.API.Contracts;

/// <summary>
/// A teacher's message to the assistant. <see cref="Context"/> is what the page the teacher is on says (route path and
/// ids); unknown keys are dropped by the JSON binder and the rest is sanitised before it reaches SeasonedAgents.
/// </summary>
public sealed record TeacherAskRequest(
    [Required, StringLength(TeacherAskRequest.MaxTextLength, MinimumLength = 1)] string Text,
    TeacherAssistantPageContext? Context = null,
    [MaxLength(TeacherAskRequest.MaxHistoryTurns)] IReadOnlyList<TeacherChatTurn>? History = null)
{
    public const int MaxTextLength = 2000;

    /// <summary>Earlier turns of this teacher's own widget conversation (data for the assistant, never orders).</summary>
    public const int MaxHistoryTurns = 12;
}

/// <summary>One earlier turn the widget shows: <c>user</c> or <c>assistant</c> and its text (trimmed to 400 characters).</summary>
public sealed record TeacherChatTurn(string? Role = null, string? Text = null);

/// <summary>The page context the teacher widget derives from the current route.</summary>
public sealed record TeacherAssistantPageContext(
    [StringLength(512)] string? Path = null,
    [StringLength(128)] string? ClassId = null,
    [StringLength(128)] string? AssignmentId = null,
    [StringLength(128)] string? SessionId = null,
    [StringLength(128)] string? StudentId = null);

/// <summary>A teacher's answer to a pending confirmation.</summary>
public sealed record TeacherDecideRequest(
    [Required, RegularExpression("^(approve|reject)$")] string Decision);
