using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;

namespace ToeicSpace.Classroom.Application.Features.ClassroomMaterials;

public sealed record ClassroomMaterialActor(Guid UserId, bool IsAdmin, bool IsTeacher, bool IsUser);

public sealed record ListClassroomMaterialsQuery(
    Guid ClassId,
    Guid? SessionId,
    ClassroomMaterialActor Actor) : IRequest<IReadOnlyList<ClassroomMaterialDto>>;

public sealed record GetClassroomMaterialQuery(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor) : IRequest<ClassroomMaterialDto>;

public sealed record GetClassroomMaterialDownloadUrlQuery(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor) : IRequest<ClassroomMaterialDownloadDto>;

public sealed record UploadClassroomMaterialCommand(
    Guid ClassId,
    ClassroomMaterialActor Actor,
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content) : IRequest<ClassroomMaterialUploadDto>;

public sealed record CreateClassroomMaterialCommand(
    Guid ClassId,
    ClassroomMaterialActor Actor,
    string Title,
    string? Description,
    string Kind,
    Guid? ClassSessionId,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status) : IRequest<ClassroomMaterialDto>;

public sealed record UpdateClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor,
    string Title,
    string? Description,
    string Kind,
    Guid? ClassSessionId,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status) : IRequest<ClassroomMaterialDto>;

public sealed record SetClassroomMaterialStatusCommand(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor,
    string Status) : IRequest<ClassroomMaterialDto>;

public sealed record EditClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor,
    string Title,
    string? Description,
    Guid? ClassSessionId,
    string Kind,
    string? ObjectKey,
    string? FileName,
    string? ContentType,
    long? SizeBytes,
    string? ExternalUrl,
    string Status) : IRequest<ClassroomMaterialDto>;

public sealed record DeleteClassroomMaterialCommand(
    Guid ClassId,
    Guid Id,
    ClassroomMaterialActor Actor) : IRequest;
