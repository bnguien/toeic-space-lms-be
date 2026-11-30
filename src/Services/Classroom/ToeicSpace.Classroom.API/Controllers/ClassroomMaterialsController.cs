using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Exceptions;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Infrastructure.Persistence;

namespace ToeicSpace.Classroom.API.Controllers;

public sealed record MaterialUploadResponse(string ObjectKey, string FileName, string ContentType, long SizeBytes);
public sealed record MaterialDownloadResponse(string DownloadUrl);
public sealed record ClassroomMaterialRequest(string Title, string? Description, string Kind,
    Guid? ClassSessionId, string? ObjectKey, string? FileName, string? ContentType,
    long? SizeBytes, string? ExternalUrl, string Status);
public sealed record ClassroomMaterialStatusRequest(string Status);
public sealed record ClassroomMaterialEditRequest(string Title, string? Description, Guid? ClassSessionId,
    string Kind, string? ObjectKey, string? FileName, string? ContentType, long? SizeBytes, string? ExternalUrl, string Status);
public sealed record ClassroomMaterialView(Guid Id, Guid ClassId, Guid? ClassSessionId, string Title,
    string? Description, string Kind, string? FileName, string? ContentType, long? SizeBytes,
    string? ExternalUrl, string Status, DateTime CreatedAt, DateTime UpdatedAt, string? AccessUrl);

[ApiController]
[Route("api/v1/classes/{classId:guid}/materials")]
[Authorize(Roles = "Admin,Teacher,User")]
public sealed class ClassroomMaterialsController(ClassroomDbContext db, IObjectStorageService storage) : ControllerBase
{
    private Guid ActorId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);
    private bool IsAdmin => User.IsInRole("Admin");

    [HttpGet]
    public async Task<IReadOnlyList<ClassroomMaterialView>> List(Guid classId, [FromQuery] Guid? sessionId,
        CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: false, ct);
        var query = db.ClassroomMaterials.AsNoTracking().Where(x => x.ClassId == classId);
        if (sessionId.HasValue) query = query.Where(x => x.ClassSessionId == null || x.ClassSessionId == sessionId);
        if (!CanManage(classId)) query = query.Where(x => x.Status == "Published");
        var rows = await query.OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        var result = new List<ClassroomMaterialView>(rows.Count);
        foreach (var row in rows) result.Add(await ToView(row, IsFile(row), ct));
        return result;
    }

    [HttpPost("uploads")]
    [Authorize(Roles = "Admin,Teacher")]
    [RequestSizeLimit(55_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55_000_000)]
    public async Task<MaterialUploadResponse> Upload(Guid classId, IFormFile file, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: true, ct);
        if (file is null) throw new ClassRuleException("invalid_material_file", "A file is required.");
        ValidateFile(file.FileName, file.ContentType, file.Length);
        var fileName = Path.GetFileName(file.FileName);
        var key = $"classroom/{classId:D}/{Guid.NewGuid():N}/{fileName}";
        await using var stream = file.OpenReadStream();
        await storage.UploadAsync(key, stream, file.ContentType, ct);
        return new MaterialUploadResponse(key, fileName, file.ContentType, file.Length);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Teacher")]
    public async Task<ActionResult<ClassroomMaterialView>> Create(Guid classId, ClassroomMaterialRequest request, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: true, ct);
        Validate(request, classId);
        await ValidateSession(classId, request.ClassSessionId, ct);
        var now = DateTime.UtcNow;
        var item = new ClassroomMaterial
        {
            ClassId = classId, ClassSessionId = request.ClassSessionId, CreatedBy = ActorId,
            Title = request.Title.Trim(), Description = request.Description?.Trim(), Kind = request.Kind,
            ObjectKey = request.ObjectKey, FileName = request.FileName, ContentType = request.ContentType,
            SizeBytes = request.SizeBytes, ExternalUrl = request.ExternalUrl, Status = request.Status,
            CreatedAt = now, UpdatedAt = now
        };
        db.ClassroomMaterials.Add(item);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { classId, id = item.Id }, await ToView(item, false, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ClassroomMaterialView> Get(Guid classId, Guid id, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: false, ct);
        var item = await Find(classId, id, ct);
        if (!CanManage(classId) && item.Status != "Published") throw Forbidden();
        return await ToView(item, IsFile(item), ct);
    }

    [HttpGet("{id:guid}/download-url")]
    public async Task<MaterialDownloadResponse> GetDownloadUrl(Guid classId, Guid id, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: false, ct);
        var item = await Find(classId, id, ct);
        if (!CanManage(classId) && item.Status != "Published") throw Forbidden();
        if (item.ObjectKey is null || item.FileName is null) throw ClassRuleException.NotFound();
        var url = await storage.GenerateDownloadUrlAsync(item.ObjectKey, item.FileName, TimeSpan.FromMinutes(5), ct);
        return new MaterialDownloadResponse(url);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,Teacher")]
    public async Task<ClassroomMaterialView> Update(Guid classId, Guid id, ClassroomMaterialRequest request, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: true, ct);
        Validate(request, classId);
        await ValidateSession(classId, request.ClassSessionId, ct);
        var item = await Find(classId, id, ct);
        item.Title = request.Title.Trim(); item.Description = request.Description?.Trim();
        item.ClassSessionId = request.ClassSessionId; item.Kind = request.Kind; item.ObjectKey = request.ObjectKey;
        item.FileName = request.FileName; item.ContentType = request.ContentType; item.SizeBytes = request.SizeBytes;
        item.ExternalUrl = request.ExternalUrl; item.Status = request.Status; item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await ToView(item, false, ct);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Delete(Guid classId, Guid id, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: true, ct);
        var material = await Find(classId, id, ct);
        if (material.ObjectKey is not null) await storage.DeleteAsync(material.ObjectKey, ct);
        db.ClassroomMaterials.Remove(material);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "Admin,Teacher")]
    public async Task<ClassroomMaterialView> SetStatus(Guid classId, Guid id,
        ClassroomMaterialStatusRequest request, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: true, ct);
        if (request.Status is not ("Draft" or "Published"))
            throw new ClassRuleException("invalid_material_status", "Status must be Draft or Published.");
        var item = await Find(classId, id, ct);
        item.Status = request.Status;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await ToView(item, false, ct);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Roles = "Admin,Teacher")]
    public async Task<ClassroomMaterialView> Edit(Guid classId, Guid id,
        ClassroomMaterialEditRequest request, CancellationToken ct)
    {
        await EnsureClassAccess(classId, manage: true, ct);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200 || request.Description?.Length > 2000)
            throw new ClassRuleException("invalid_material", "A title up to 200 characters and description up to 2000 characters are required.");
        await ValidateSession(classId, request.ClassSessionId, ct);
        var item = await Find(classId, id, ct);
        if (request.Kind is not ("File" or "Link") || request.Status is not ("Draft" or "Published"))
            throw new ClassRuleException("invalid_material", "Invalid material type or status.");
        if (request.Kind == "Link")
        {
            if (string.IsNullOrWhiteSpace(request.ExternalUrl) || !Uri.TryCreate(request.ExternalUrl, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https"))
                throw new ClassRuleException("invalid_material_link", "Provide a valid HTTP or HTTPS URL.");
            item.Kind = "Link"; item.ObjectKey = null; item.FileName = null; item.ContentType = null;
            item.SizeBytes = null; item.ExternalUrl = request.ExternalUrl;
        }
        else if (request.ObjectKey is not null)
        {
            var replacement = new ClassroomMaterialRequest(request.Title, request.Description, request.Kind,
                request.ClassSessionId, request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes, null, request.Status);
            Validate(replacement, classId);
            item.Kind = "File"; item.ObjectKey = request.ObjectKey; item.FileName = request.FileName;
            item.ContentType = request.ContentType; item.SizeBytes = request.SizeBytes; item.ExternalUrl = null;
        }
        else if (item.Kind != "File")
            throw new ClassRuleException("invalid_material_file", "Choose a file when changing a link to a file.");
        if (item.Status == "Draft" && request.Status == "Published")
            item.Status = "Published";
        else item.Status = request.Status;
        item.Title = request.Title.Trim(); item.Description = request.Description?.Trim();
        item.ClassSessionId = request.ClassSessionId; item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await ToView(item, false, ct);
    }

    private async Task EnsureClassAccess(Guid classId, bool manage, CancellationToken ct)
    {
        if (!await db.Classes.AnyAsync(x => x.Id == classId, ct)) throw ClassRuleException.NotFound();
        if (IsAdmin) return;
        var allowed = User.IsInRole("Teacher")
            ? await db.ClassInstructors.AnyAsync(x => x.ClassId == classId && x.TeacherId == ActorId && x.UnassignedAt == null, ct)
            : !manage && User.IsInRole("User") && await db.ClassEnrollments.AnyAsync(x =>
                x.ClassId == classId && x.StudentId == ActorId && x.Status == EnrollmentStatus.Active && x.WithdrawnAt == null, ct);
        if (!allowed) throw Forbidden();
    }

    private bool CanManage(Guid classId) => IsAdmin || User.IsInRole("Teacher");
    private async Task<ClassroomMaterial> Find(Guid classId, Guid id, CancellationToken ct) =>
        await db.ClassroomMaterials.FirstOrDefaultAsync(x => x.Id == id && x.ClassId == classId, ct)
        ?? throw ClassRuleException.NotFound();
    private async Task ValidateSession(Guid classId, Guid? sessionId, CancellationToken ct)
    {
        if (sessionId.HasValue && !await db.ClassSessions.AnyAsync(x => x.Id == sessionId && x.ClassId == classId, ct))
            throw new ClassRuleException("session_not_found", "Session does not belong to this class.", 404);
    }

    private async Task<ClassroomMaterialView> ToView(ClassroomMaterial x, bool includeAccessUrl, CancellationToken ct) => new(x.Id, x.ClassId,
        x.ClassSessionId, x.Title, x.Description, x.Kind, x.FileName, x.ContentType, x.SizeBytes,
        x.ExternalUrl, x.Status, x.CreatedAt, x.UpdatedAt,
        includeAccessUrl && x.ObjectKey is not null ? await storage.GenerateReadUrlAsync(x.ObjectKey,
            TimeSpan.FromMinutes(5), ct) : null);

    private static bool IsFile(ClassroomMaterial x) => x.ObjectKey is not null;
    private static ClassRuleException Forbidden() => new("forbidden_material", "You do not have access to this classroom material.", 403);

    private static void ValidateFile(string name, string contentType, long size)
    {
        var allowed = contentType == "application/pdf" || (!string.IsNullOrWhiteSpace(contentType) &&
            (contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)));
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || !allowed || size is <= 0 or > 52428800)
            throw new ClassRuleException("invalid_material_file", "File must be PDF, audio, image, or video and no larger than 50 MB.");
    }

    private static void Validate(ClassroomMaterialRequest r, Guid classId)
    {
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Trim().Length > 200 || r.Description?.Length > 2000)
            throw new ClassRuleException("invalid_material", "A title up to 200 characters and description up to 2000 characters are required.");
        if (r.Status is not ("Draft" or "Published")) throw new ClassRuleException("invalid_material_status", "Status must be Draft or Published.");
        if (r.Kind == "Link")
        {
            if (string.IsNullOrWhiteSpace(r.ExternalUrl) || r.ExternalUrl.Length > 2048
                || !Uri.TryCreate(r.ExternalUrl, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https") || r.ObjectKey is not null)
                throw new ClassRuleException("invalid_material_link", "Provide a valid HTTP or HTTPS URL.");
        }
        else if (r.Kind == "File")
        {
            if (string.IsNullOrWhiteSpace(r.ObjectKey) || !r.ObjectKey.StartsWith($"classroom/{classId:D}/", StringComparison.Ordinal)
                || r.FileName is null || r.ContentType is null || r.SizeBytes is null)
                throw new ClassRuleException("invalid_material_file", "A valid uploaded file is required.");
            ValidateFile(r.FileName, r.ContentType, r.SizeBytes.Value);
        }
        else throw new ClassRuleException("invalid_material_kind", "Kind must be File or Link.");
    }
}
