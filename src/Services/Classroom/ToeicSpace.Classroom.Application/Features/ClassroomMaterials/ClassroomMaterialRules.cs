using ToeicSpace.Classroom.Application.Services;
using ToeicSpace.Classroom.Application.Common.Authorization;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials;

internal static class ClassroomMaterialRules
{
    public static async Task EnsureClassAccessAsync(
        ClassAccessService access,
        IClassroomMaterialRepository materials,
        Guid classId,
        ClassroomActor actor,
        bool manage,
        CancellationToken ct)
    {
        if (actor.IsStaff)
        {
            try
            {
                await access.EnsureStaffAsync(classId, actor.UserId, actor.IsAdmin, ct);
            }
            catch (ClassRuleException ex) when (ex.Code == "forbidden_class")
            {
                throw Forbidden();
            }
            return;
        }

        // Materials distinguish a missing class (404) from lack of membership (403).
        if (!await materials.ClassExistsAsync(classId, ct)) throw ClassRuleException.NotFound();
        if (manage || !actor.IsUser) throw Forbidden();
        try
        {
            await access.EnsureStudentAsync(classId, actor.UserId, ct);
        }
        catch (ClassRuleException ex) when (ex.Code == "class_not_found")
        {
            throw Forbidden();
        }
    }

    public static async Task EnsureSessionAsync(
        IClassroomMaterialRepository materials,
        Guid classId,
        Guid? sessionId,
        CancellationToken ct)
    {
        if (sessionId.HasValue &&
            !await materials.SessionBelongsToClassAsync(classId, sessionId.Value, ct))
            throw new ClassRuleException("session_not_found", "Session does not belong to this class.", 404);
    }

    public static void ValidateMaterial(
        Guid classId,
        string title,
        string? description,
        string kind,
        string? objectKey,
        string? fileName,
        string? contentType,
        long? sizeBytes,
        string? externalUrl,
        string status)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200 || description?.Length > 2000)
            throw new ClassRuleException("invalid_material",
                "A title up to 200 characters and description up to 2000 characters are required.");
        if (status is not ("Draft" or "Published"))
            throw new ClassRuleException("invalid_material_status", "Status must be Draft or Published.");

        if (kind == "Link")
        {
            if (string.IsNullOrWhiteSpace(externalUrl) || externalUrl.Length > 2048 ||
                !Uri.TryCreate(externalUrl, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https") || objectKey is not null)
                throw new ClassRuleException("invalid_material_link", "Provide a valid HTTP or HTTPS URL.");
        }
        else if (kind == "File")
        {
            if (string.IsNullOrWhiteSpace(objectKey) ||
                !objectKey.StartsWith($"classroom/{classId:D}/", StringComparison.Ordinal) ||
                fileName is null || contentType is null || sizeBytes is null)
                throw new ClassRuleException("invalid_material_file", "A valid uploaded file is required.");
            ValidateFile(fileName, contentType, sizeBytes.Value);
        }
        else
            throw new ClassRuleException("invalid_material_kind", "Kind must be File or Link.");
    }

    public static void ValidateFile(string name, string contentType, long size)
    {
        if (!ClassroomFileTypes.IsPdfOrMedia(contentType) ||
            !ClassroomFileTypes.HasValidMetadata(name, size))
            throw new ClassRuleException("invalid_material_file",
                "File must be PDF, audio, image, or video and no larger than 50 MB.");
    }

    public static void ValidateEdit(string title, string? description)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200 || description?.Length > 2000)
            throw new ClassRuleException("invalid_material",
                "A title up to 200 characters and description up to 2000 characters are required.");
    }

    public static void ValidateEditLink(string? externalUrl)
    {
        if (string.IsNullOrWhiteSpace(externalUrl) ||
            !Uri.TryCreate(externalUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
            throw new ClassRuleException("invalid_material_link", "Provide a valid HTTP or HTTPS URL.");
    }

    public static async Task<ClassroomMaterial> FindAsync(
        IClassroomMaterialRepository materials, Guid classId, Guid id, CancellationToken ct) =>
        await materials.GetAsync(classId, id, ct) ?? throw ClassRuleException.NotFound();

    public static ClassRuleException Forbidden() =>
        new("forbidden_material", "You do not have access to this classroom material.", 403);

    public static void EnsurePublishedAccess(
        ClassroomMaterial item, ClassroomActor actor)
    {
        if (!actor.IsStaff && item.Status != "Published")
            throw Forbidden();
    }
}
