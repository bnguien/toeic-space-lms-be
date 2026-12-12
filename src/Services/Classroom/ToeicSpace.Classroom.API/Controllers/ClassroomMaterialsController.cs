using ToeicSpace.Classroom.API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.DTOs;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.CreateClassroomMaterial;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.DeleteClassroomMaterial;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.EditClassroomMaterial;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.SetClassroomMaterialStatus;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UpdateClassroomMaterial;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Commands.UploadClassroomMaterial;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterial;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.GetClassroomMaterialDownloadUrl;
using ToeicSpace.Classroom.Application.Features.ClassroomMaterials.Queries.ListClassroomMaterials;
using ToeicSpace.Classroom.Application.Models.ClassroomMaterials;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

[ApiController]
[Route("api/v1/classes/{classId:guid}/materials")]
[Authorize(Policy = AuthorizationPolicies.MaterialRead)]
public sealed class ClassroomMaterialsController(ISender sender) : ControllerBase
{
    private ClassroomMaterialActor Actor
    {
        get
        {
            if (!Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id))
                throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);
            return new ClassroomMaterialActor(
                id,
                User.IsInRole("Admin"),
                User.IsInRole("Teacher"),
                User.IsInRole("User"));
        }
    }

    [HttpGet]
    public async Task<IReadOnlyList<ClassroomMaterialView>> List(
        Guid classId, [FromQuery] Guid? sessionId, CancellationToken ct)
    {
        var result = await sender.Send(new ListClassroomMaterialsQuery(classId, sessionId, Actor), ct);
        return result.Select(ToResponse).ToArray();
    }

    [HttpPost("uploads")]
    [Authorize(Policy = AuthorizationPolicies.MaterialManage)]
    [RequestSizeLimit(55_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55_000_000)]
    public async Task<MaterialUploadResponse> Upload(Guid classId, IFormFile file, CancellationToken ct)
    {
        if (file is null)
            throw new ClassRuleException("invalid_material_file", "A file is required.");
        await using var stream = file.OpenReadStream();
        var result = await sender.Send(new UploadClassroomMaterialCommand(
            classId, Actor, file.FileName, file.ContentType, file.Length, stream), ct);
        return new MaterialUploadResponse(
            result.ObjectKey, result.FileName, result.ContentType, result.SizeBytes);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.MaterialManage)]
    public async Task<ActionResult<ClassroomMaterialView>> Create(
        Guid classId, ClassroomMaterialRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateClassroomMaterialCommand(
            classId, Actor, request.Title, request.Description, request.Kind, request.ClassSessionId,
            request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes,
            request.ExternalUrl, request.Status), ct);
        var response = ToResponse(result);
        return CreatedAtAction(nameof(Get), new { classId, id = response.Id }, response);
    }

    [HttpGet("{id:guid}")]
    public async Task<ClassroomMaterialView> Get(Guid classId, Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetClassroomMaterialQuery(classId, id, Actor), ct);
        return ToResponse(result);
    }

    [HttpGet("{id:guid}/download-url")]
    public async Task<MaterialDownloadResponse> GetDownloadUrl(
        Guid classId, Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetClassroomMaterialDownloadUrlQuery(classId, id, Actor), ct);
        return new MaterialDownloadResponse(result.DownloadUrl);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.MaterialManage)]
    public async Task<ClassroomMaterialView> Update(
        Guid classId, Guid id, ClassroomMaterialRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new UpdateClassroomMaterialCommand(
            classId, id, Actor, request.Title, request.Description, request.Kind, request.ClassSessionId,
            request.ObjectKey, request.FileName, request.ContentType, request.SizeBytes,
            request.ExternalUrl, request.Status), ct);
        return ToResponse(result);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.MaterialManage)]
    public async Task<IActionResult> Delete(Guid classId, Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteClassroomMaterialCommand(classId, id, Actor), ct);
        return NoContent();
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = AuthorizationPolicies.MaterialManage)]
    public async Task<ClassroomMaterialView> SetStatus(
        Guid classId, Guid id, ClassroomMaterialStatusRequest request, CancellationToken ct)
    {
        var result = await sender.Send(
            new SetClassroomMaterialStatusCommand(classId, id, Actor, request.Status), ct);
        return ToResponse(result);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.MaterialManage)]
    public async Task<ClassroomMaterialView> Edit(
        Guid classId, Guid id, ClassroomMaterialEditRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new EditClassroomMaterialCommand(
            classId, id, Actor, request.Title, request.Description, request.ClassSessionId,
            request.Kind, request.ObjectKey, request.FileName, request.ContentType,
            request.SizeBytes, request.ExternalUrl, request.Status), ct);
        return ToResponse(result);
    }

    private static ClassroomMaterialView ToResponse(ClassroomMaterialDto material) =>
        new(material.Id, material.ClassId, material.ClassSessionId, material.Title, material.Description,
            material.Kind, material.FileName, material.ContentType, material.SizeBytes, material.ExternalUrl,
            material.Status, material.CreatedAt, material.UpdatedAt, material.AccessUrl);
}
