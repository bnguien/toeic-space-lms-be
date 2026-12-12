using ClosedXML.Excel;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Services.Gradebook;

public sealed class GradebookExporter : IGradebookExporter
{
    /// <summary>Neutralises spreadsheet formula injection from user-controlled text (names, titles, emails).</summary>
    public static string Safe(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    private static string Status(CellStatus status) => status switch
    {
        CellStatus.Completed => "Hoàn thành",
        CellStatus.Late => "Nộp muộn",
        CellStatus.Overdue => "Quá hạn",
        CellStatus.Pending => "Chờ công bố",
        CellStatus.Submitted => "Đã nộp, chưa có điểm chính thức",
        _ => "Chưa làm"
    };

    private static void Header(IXLWorksheet sheet, int row, IEnumerable<string> titles)
    {
        var column = 1;
        foreach (var title in titles) sheet.Cell(row, column++).Value = Safe(title);
        var range = sheet.Range(row, 1, row, column - 1);
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.LightGray;
    }

    public byte[] ExportClass(GradebookDto g)
    {
        using var workbook = new XLWorkbook();

        var overview = workbook.AddWorksheet("Tổng quan lớp");
        (string, object?)[] facts =
        [
            ("Mã lớp", Safe(g.Class.Code)), ("Tên lớp", Safe(g.Class.Name)), ("Giáo viên", Safe(g.Class.TeacherName)),
            ("Số học viên", g.Summary.StudentCount), ("Số bài giao", g.Summary.AssignmentCount),
            ("Điểm trung bình (%)", g.Summary.AveragePercent), ("Tỷ lệ hoàn thành (%)", g.Summary.CompletionRate),
            ("Số bài quá hạn", g.Summary.OverdueCount), ("Chuyên cần (%)", g.Summary.AttendanceRate)
        ];
        for (var i = 0; i < facts.Length; i++)
        {
            overview.Cell(i + 1, 1).Value = facts[i].Item1;
            overview.Cell(i + 1, 1).Style.Font.Bold = true;
            overview.Cell(i + 1, 2).Value = facts[i].Item2 is { } v ? XLCellValue.FromObject(v) : Blank.Value;
        }

        var scores = workbook.AddWorksheet("Bảng điểm");
        Header(scores, 1, new[] { "Học viên", "Email", "Đã giao", "Hoàn thành", "Quá hạn", "Hoàn thành (%)", "Điểm TB (%)", "Chuyên cần (%)" }
            .Concat(g.Assignments.Select(a => a.Title)));
        for (var r = 0; r < g.Rows.Count; r++)
        {
            var row = g.Rows[r];
            var line = r + 2;
            scores.Cell(line, 1).Value = Safe(row.Name);
            scores.Cell(line, 2).Value = Safe(row.Email);
            scores.Cell(line, 3).Value = row.Assigned;
            scores.Cell(line, 4).Value = row.Completed;
            scores.Cell(line, 5).Value = row.Overdue;
            scores.Cell(line, 6).Value = row.CompletionRate;
            if (row.AveragePercent is { } avg) scores.Cell(line, 7).Value = avg;
            if (row.AttendanceRate is { } att) scores.Cell(line, 8).Value = att;
            for (var c = 0; c < row.Cells.Count; c++)
            {
                var cell = row.Cells[c];
                var target = scores.Cell(line, 9 + c);
                if (cell.ScorePercent is { } score) target.Value = score;
                else target.Value = Status(cell.Status);
            }
        }

        var attendance = workbook.AddWorksheet("Chuyên cần");
        Header(attendance, 1, ["Học viên", "Email", "Số buổi đã ghi nhận", "Chuyên cần (%)"]);
        for (var r = 0; r < g.Rows.Count; r++)
        {
            attendance.Cell(r + 2, 1).Value = Safe(g.Rows[r].Name);
            attendance.Cell(r + 2, 2).Value = Safe(g.Rows[r].Email);
            attendance.Cell(r + 2, 3).Value = g.Rows[r].AttendanceRecorded;
            if (g.Rows[r].AttendanceRate is { } rate) attendance.Cell(r + 2, 4).Value = rate;
        }

        foreach (var sheet in workbook.Worksheets) sheet.Columns().AdjustToContents(1, 200, 8, 60);
        return Save(workbook);
    }

    public byte[] ExportReport(IReadOnlyList<ClassReportRowDto> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Báo cáo theo lớp");
        Header(sheet, 1, ["Mã lớp", "Tên lớp", "Trạng thái", "Giáo viên", "Học viên", "Bài giao",
            "Điểm TB (%)", "Hoàn thành (%)", "Quá hạn", "Chuyên cần (%)"]);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var line = i + 2;
            sheet.Cell(line, 1).Value = Safe(row.Code);
            sheet.Cell(line, 2).Value = Safe(row.Name);
            sheet.Cell(line, 3).Value = row.Status.ToString();
            sheet.Cell(line, 4).Value = Safe(row.TeacherName);
            sheet.Cell(line, 5).Value = row.StudentCount;
            sheet.Cell(line, 6).Value = row.AssignmentCount;
            if (row.AveragePercent is { } avg) sheet.Cell(line, 7).Value = avg;
            sheet.Cell(line, 8).Value = row.CompletionRate;
            sheet.Cell(line, 9).Value = row.OverdueCount;
            if (row.AttendanceRate is { } att) sheet.Cell(line, 10).Value = att;
        }

        sheet.Columns().AdjustToContents(1, 200, 8, 60);
        return Save(workbook);
    }

    private static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
