using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.Services;

public static class PostPublicationRules
{
    private static ClassPost Activity(Guid classroom, Guid reference, string key, Guid? author, string title,
        string summary, string type = "Session") => new()
    {
        ClassId = classroom, ReferenceId = reference, SourceEventId = key, PostType = type,
        AuthorId = author == Guid.Empty ? null : author, Title = Preview(title, 200), Content = summary
    };

    public static string Preview(string? value, int limit = 100)
    {
        var text = new string((value ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim();
        if (text.Length <= limit) return text;
        return text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }

    public static bool IsPropagated(string action, bool roomCovered) =>
        action is "CancelledBySchedule" or "ScheduleUpdated" or "Generated" ||
        action == "DefaultRoomChanged" && roomCovered;

    public static ClassPost? Assignment(ClassAssignment a, bool addedOrStatusChanged) =>
        addedOrStatusChanged && a.Status == AssignmentStatus.Published
            ? Activity(a.ClassId, a.Id, $"assignment:{a.Id:N}",
                a.UpdatedBy == Guid.Empty ? a.CreatedBy : a.UpdatedBy, a.Title, "Bài tập mới", "Assignment")
            : null;

    public static ClassPost? Material(ClassroomMaterial m, bool addedOrStatusChanged) =>
        addedOrStatusChanged && m.Status == "Published"
            ? Activity(m.ClassId, m.Id, $"material:{m.Id:N}", m.PublisherId ?? m.CreatedBy,
                m.Title, "Tài liệu mới", "Material")
            : null;

    public static ClassPost? DefaultRoom(Class c) => c.Status == ClassStatus.Deleted ? null :
        Activity(c.Id, c.Id, $"room:{c.Id:N}:{c.Version}", c.UpdatedBy,
            "Cập nhật phòng học", "Phòng học mặc định của lớp đã thay đổi.");

    public static ClassPost? Meeting(InstantMeeting room, bool added, bool urlChanged, bool endChanged)
    {
        if (room.MeetingUrl == null || !(room.IsActive ? added || urlChanged : endChanged && !urlChanged))
            return null;
        return Activity(room.ClassId, room.Id, $"meeting:{room.Id:N}:{(room.IsActive ? "open" : "closed")}",
            room.TeacherId, room.IsActive ? "Đã mở phòng học" : "Đã đóng phòng học trên LMS",
            $"Phòng học trực tuyến · {room.EndedAt ?? room.CreatedAt:dd/MM/yyyy HH:mm} UTC.");
    }

    public static ClassPost? Schedule(ClassSchedule schedule, ClassSchedule? before, Guid actor)
    {
        if (before != null && before.TeacherId == schedule.TeacherId && before.Mode == schedule.Mode &&
            before.StartTime == schedule.StartTime && before.EndTime == schedule.EndTime &&
            before.EffectiveFrom == schedule.EffectiveFrom && before.EffectiveTo == schedule.EffectiveTo &&
            before.TimeZoneId == schedule.TimeZoneId && before.ClassId == schedule.ClassId &&
            before.CreatedAt == schedule.CreatedAt &&
            before.DaysOfWeek.Order().SequenceEqual(schedule.DaysOfWeek.Order()) &&
            before.ExcludeDates.Order().SequenceEqual(schedule.ExcludeDates.Order())) return null;
        var action = before == null ? "created" : "updated";
        var days = string.Join(", ", schedule.DaysOfWeek.Order().Select(d => d == DayOfWeek.Sunday ? "CN" : $"T{(int)d + 1}"));
        var previous = before == null ? "" : $" (trước: {before.StartTime:HH:mm}–{before.EndTime:HH:mm})";
        return Activity(schedule.ClassId, schedule.Id, $"schedule:{schedule.Id:N}:{action}:{schedule.Version}",
            actor, before == null ? "Lịch học mới" : "Thay đổi lịch học",
            $"{days}, {schedule.StartTime:HH:mm}–{schedule.EndTime:HH:mm} {schedule.TimeZoneId}{previous}. " +
            $"{schedule.EffectiveFrom:dd/MM/yyyy}–{schedule.EffectiveTo:dd/MM/yyyy}.");
    }

    public static ClassPost? Session(ClassSession s, ClassSession? before, Guid actor)
    {
        var change = before == null ? (s.ClassScheduleId == null ? "added" : null)
            : before.Status != s.Status && s.Status == SessionStatus.Cancelled ? "cancelled"
            : before.Status != s.Status && s.Status == SessionStatus.Completed ? "completed"
            : before.StartAt != s.StartAt || before.EndAt != s.EndAt || before.RoomId != s.RoomId ||
              before.Mode != s.Mode ? "updated" : null;
        if (change == null) return null;
        var label = change switch
        {
            "added" => "Buổi học mới", "cancelled" => "Đã hủy buổi học",
            "completed" => "Đã hoàn thành buổi học", _ => "Cập nhật buổi học"
        };
        var old = change == "updated" ? $"Trước: {before!.StartAt:dd/MM/yyyy HH:mm}–{before!.EndAt:HH:mm} UTC. " : "";
        return Activity(s.ClassId, s.Id, $"session:{s.Id:N}:{change}:{s.Version}",
            actor, label,
            $"{Preview(s.Title)}. {old}{s.StartAt:dd/MM/yyyy HH:mm}–{s.EndAt:HH:mm} UTC. {s.Mode}.");
    }
}
