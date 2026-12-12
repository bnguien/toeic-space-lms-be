using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ToeicSpace.Classroom.API.Contracts.Assignments;

public sealed class SaveAssignmentSubmissionGradeRequest
{
    private string? feedback;

    [Required]
    public decimal? Score { get; init; }
    public bool SelectEffective { get; init; }

    public string? Feedback
    {
        get => feedback;
        init
        {
            feedback = value;
            HasFeedback = true;
        }
    }

    [JsonIgnore]
    public bool HasFeedback { get; private set; }
}
