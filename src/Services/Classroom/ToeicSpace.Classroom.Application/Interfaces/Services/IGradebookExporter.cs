using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Interfaces.Services;

public interface IGradebookExporter
{
    byte[] ExportClass(GradebookDto gradebook);
    byte[] ExportReport(IReadOnlyList<ClassReportRowDto> rows);
}
