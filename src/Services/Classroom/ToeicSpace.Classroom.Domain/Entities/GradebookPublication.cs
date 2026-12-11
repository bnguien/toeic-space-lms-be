using System.ComponentModel.DataAnnotations.Schema;

namespace ToeicSpace.Classroom.Domain.Entities;

/// <summary>Marks a class assignment's scores as published to the class's students.</summary>
public sealed class GradebookPublication
{
    public Guid ClassId { get; set; }
    public Guid AssignmentId { get; set; }
    public DateTime PublishedAt { get; set; }
    public Guid PublishedBy { get; set; }

    [NotMapped]
    public string? AssignmentTitle { get; set; }
}
