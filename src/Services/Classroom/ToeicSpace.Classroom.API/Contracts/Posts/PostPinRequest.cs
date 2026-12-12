using System.Text.Json.Serialization;

namespace ToeicSpace.Classroom.API.Contracts.Posts;

public sealed record PostPinRequest([property: JsonRequired] bool IsPinned);
