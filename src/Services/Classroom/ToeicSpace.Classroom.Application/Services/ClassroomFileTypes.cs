namespace ToeicSpace.Classroom.Application.Services;

internal static class ClassroomFileTypes
{
    internal const int MaxFileNameLength = 255;
    internal const long MaxClassroomUploadBytes = 50L * 1024 * 1024;

    internal static readonly IReadOnlyDictionary<string, string> DocumentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf", [".doc"] = "application/msword",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xls"] = "application/vnd.ms-excel",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".ppt"] = "application/vnd.ms-powerpoint",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
            [".webp"] = "image/webp", [".gif"] = "image/gif",
            [".mp3"] = "audio/mpeg", [".m4a"] = "audio/mp4", [".wav"] = "audio/wav",
            [".ogg"] = "audio/ogg", [".webm"] = "audio/webm"
        };

    internal static bool IsPdfOrMedia(string contentType) =>
        contentType == "application/pdf" || (!string.IsNullOrWhiteSpace(contentType) &&
            (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
             contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
             contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)));

    internal static bool HasValidMetadata(string name, long size) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= MaxFileNameLength &&
        size is > 0 and <= MaxClassroomUploadBytes;
}
