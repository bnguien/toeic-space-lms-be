using Microsoft.Extensions.Options;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Infrastructure.Services.Assessment;

public sealed class PracticeAppOptions
{
    public const string SectionName = "PracticeApp";

    /// <summary>
    /// Public origin of a separate practice app, e.g. <c>https://practice.example.com</c>. Empty = the LMS frontend
    /// runs the exam room itself and receives a relative path.
    /// </summary>
    public string? BaseUrl { get; set; }
}

/// <summary>Builds links to the exam room of a test and the setup page of a practice set.</summary>
public sealed class PracticeAppLinks(IOptions<PracticeAppOptions> options) : IPracticeAppLinks
{
    public string Launch(AssignmentKind kind, Guid sourceId)
    {
        var path = kind == AssignmentKind.Test
            ? $"/practice/tests/{sourceId:D}/exam"
            : $"/practice/parts/{sourceId:D}";
        var baseUrl = options.Value.BaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl)) return path;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var origin))
            throw new ClassRuleException("practice_app_unavailable", "The practice app URL is invalid.", 503);
        return new Uri(new Uri(origin.AbsoluteUri.TrimEnd('/') + "/"), path.TrimStart('/')).AbsoluteUri;
    }
}
