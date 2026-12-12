using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Interfaces;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Application.Services.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UploadPostAttachment;

public sealed class UploadPostAttachmentHandler(PostAccess access, IPostRepository posts, IUnitOfWork unit, IObjectStorageService storage)
    : IRequestHandler<UploadPostAttachmentCommand, PostFileDto>
{
    public async Task<PostFileDto> Handle(UploadPostAttachmentCommand r, CancellationToken ct)
    {
        await access.CheckAsync(r.ClassId, r.Actor, ct);
        var name = Path.GetFileName(r.FileName.Replace('\\', '/'));
        var extension = Path.GetExtension(name).ToLowerInvariant();
        var mime = extension switch
        {
            ".mp4" => "video/mp4",
            ".mov" => "video/quicktime",
            ".webm" when r.ContentType == "video/webm" => "video/webm",
            _ => ClassroomFileTypes.DocumentTypes.GetValueOrDefault(extension)
        };
        if (mime == null || !mime.Equals(r.ContentType, StringComparison.OrdinalIgnoreCase)
            || !PostRules.Plain(name) || name.Any(char.IsControl))
            throw new ClassRuleException("invalid_attachment", "Invalid file name, format or media type.");
        if (mime.StartsWith("image/") || mime.StartsWith("audio/") || mime.StartsWith("video/") || mime == "application/pdf")
            ClassroomMaterialRules.ValidateFile(name, mime, r.SizeBytes);

        var file = new ClassPostAttachment
        {
            ClassId = r.ClassId, UploadedBy = r.Actor.UserId, FileName = name, ContentType = mime,
            ObjectKey = $"posts/{r.ClassId:D}/{Guid.NewGuid():N}", SizeBytes = r.SizeBytes, Status = "Uploading"
        };
        // Record the key first so even a process crash leaves a recoverable upload.
        posts.Add(file);
        await unit.SaveChangesAsync(ct);
        await storage.UploadAsync(file.ObjectKey, r.Content, mime, ct);
        file.Status = "Ready";
        await unit.SaveChangesAsync(ct);
        return new(file.Id, name, mime, file.SizeBytes);
    }
}
