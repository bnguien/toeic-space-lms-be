using ToeicSpace.Classroom.Application.DTOs.Enrollments;
using ToeicSpace.Classroom.Application.Features.Enrollments.Commands.EnrollStudent;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Enrollments.Commands.ImportStudents;

public sealed class EnrollmentImportRowProcessor(IStudentReadRepository students, ISender sender)
{
    public async Task<ImportStudentRowResult> ProcessAsync(
        Guid classId, Guid adminId, EnrollmentImportRow row, bool notifyTeacher, CancellationToken ct)
    {
        Guid? studentId = null;
        try
        {
            if (row.Email is not null)
            {
                var student = await students.GetByEmailAsync(row.Email, ct);
                if (student is null)
                    return new(row.RowNumber, null, null, "student_not_synchronized",
                        "Student data is not synchronized yet. Retry later.");

                studentId = student.StudentId;
            }
            else if (Guid.TryParse(row.StudentId, out var parsedId))
                studentId = parsedId;

            if (studentId is null)
                return new(row.RowNumber, null, null, "missing_student", "Student identifier is missing.");

            var enrollment = await sender.Send(new EnrollStudentCommand(studentId.Value)
            {
                ClassId = classId, AdminId = adminId, NotifyTeacher = notifyTeacher
            }, ct);
            return new(row.RowNumber, studentId, enrollment.Id, null, null);
        }
        catch (ClassRuleException ex)
        {
            return new(row.RowNumber, studentId, null, ex.Code, ex.Message);
        }
    }
}
