namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

public sealed record AttendanceCounts(int Present, int Late, int Absent, int Excused)
{
    public static readonly AttendanceCounts Empty = new(0, 0, 0, 0);
    public int Recorded => Present + Late + Absent + Excused;
}
