using System.Text.RegularExpressions;
using ToeicSpace.Identity.API.Contracts;

namespace ToeicSpace.Identity.API.Assistant;

/// <summary>
/// Turns the browser's page context into the <c>lms</c> object sent to SeasonedAgents. Only known keys survive; the
/// path must be a teacher route without query or fragment, and ids must be GUIDs (normalised) or the existing
/// <c>[A-Za-z0-9_:-]{1,64}</c> id format. Anything else is dropped rather than forwarded. The values are hints for
/// the assistant only: what it may do is decided by the teacher's delegated token in every service.
/// </summary>
public static partial class TeacherAssistantContext
{
    public const string Lane = "teacher";

    private const int MaxPathLength = 200;

    [GeneratedRegex("^/teacher(/[A-Za-z0-9._~-]+)*/?$")]
    private static partial Regex TeacherPath();

    [GeneratedRegex("^[A-Za-z0-9_:-]{1,64}$")]
    private static partial Regex SafeId();

    /// <summary>The sanitised <c>lms</c> object: only the keys that passed, in a fixed order.</summary>
    public static IReadOnlyDictionary<string, string> Sanitize(TeacherAssistantPageContext? context)
    {
        var lms = new Dictionary<string, string>();
        if (context is null)
        {
            return lms;
        }

        if (CleanPath(context.Path) is { } path)
        {
            lms["path"] = path;
        }

        Add(lms, "classId", context.ClassId);
        Add(lms, "assignmentId", context.AssignmentId);
        Add(lms, "sessionId", context.SessionId);
        Add(lms, "studentId", context.StudentId);
        return lms;
    }

    /// <summary>The full <c>context</c> sent to SeasonedAgents: <c>{ lane: "teacher", lms: { … } }</c>.</summary>
    public static object Build(TeacherAssistantPageContext? context)
        => new { lane = Lane, lms = Sanitize(context) };

    /// <summary>The message text without surrounding whitespace and control characters (newlines and tabs kept).</summary>
    public const int HistoryTurns = 6;
    public const int HistoryTurnChars = 400;

    /// <summary>
    /// The widget's last turns as SeasonedAgents' <c>history</c>: at most 6, role <c>user</c> or <c>assistant</c>,
    /// control characters removed, each cut to 400 characters, empty ones dropped. The teacher's own conversation
    /// only: the relay never reads history from anywhere else.
    /// </summary>
    public static IReadOnlyList<object> History(IReadOnlyList<TeacherChatTurn>? turns)
        => (turns ?? [])
            .Where(t => t.Role is "user" or "assistant")
            .Select(t => (Role: t.Role!, Text: CleanText(t.Text ?? string.Empty)))
            .Where(t => t.Text.Length > 0)
            .TakeLast(HistoryTurns)
            .Select(t => (object)new
            {
                role = t.Role,
                text = t.Text.Length > HistoryTurnChars ? t.Text[..HistoryTurnChars] : t.Text
            })
            .ToList();

    public static string CleanText(string text)
        => new string(text.Where(c => !char.IsControl(c) || c is '\n' or '\t').ToArray()).Trim();

    public static string? CleanId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (Guid.TryParse(trimmed, out var guid))
        {
            return guid == Guid.Empty ? null : guid.ToString();
        }

        return SafeId().IsMatch(trimmed) ? trimmed : null;
    }

    private static string? CleanPath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= MaxPathLength && TeacherPath().IsMatch(trimmed) ? trimmed : null;
    }

    private static void Add(Dictionary<string, string> lms, string key, string? value)
    {
        if (CleanId(value) is { } id)
        {
            lms[key] = id;
        }
    }
}
