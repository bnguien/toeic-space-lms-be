using System.Text.Json.Serialization;

namespace ToeicSpace.Classroom.API.Contracts.Posts;

public sealed record PostPermissionRequest([property: JsonRequired] bool AllowReplies);
