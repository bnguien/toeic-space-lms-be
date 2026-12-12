using System.ComponentModel.DataAnnotations;

namespace ToeicSpace.Identity.API.Contracts;

public sealed record AskAssistantRequest(
    [Required, StringLength(2000, MinimumLength = 1)] string Text,
    [MaxLength(6)] IReadOnlyList<AssistantTurn>? Context = null);
