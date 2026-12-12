using System.ComponentModel.DataAnnotations;

namespace ToeicSpace.Identity.API.Contracts;

/// <summary>One earlier chat turn included with a follow-up question.</summary>
public sealed record AssistantTurn(
    [Required, RegularExpression("^(user|assistant)$")] string Role,
    [Required, StringLength(1500)] string Text);
