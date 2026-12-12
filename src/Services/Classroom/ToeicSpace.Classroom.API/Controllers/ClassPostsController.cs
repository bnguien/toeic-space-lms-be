using ToeicSpace.Classroom.Application.Features.Posts.Queries.GetClassPosts;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostDetail;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePost;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePost;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePost;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.SetPostPin;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReplyPermission;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.GetPostReplies;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.CreatePostReply;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePostReply;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePostReply;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.AddPostHeart;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostHeart;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.UploadPostAttachment;
using ToeicSpace.Classroom.Application.Features.Posts.Queries.DownloadPostAttachment;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostAttachment;
using ToeicSpace.Classroom.Application.Features.Posts.Commands.DiscardPostAttachment;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Classroom.API.DTOs;
using ToeicSpace.Classroom.API.Security;
using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Application.Features.Posts;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.API.Controllers;

[ApiController]
[Route("api/v1/classes/{classId:guid}/posts")]
[Authorize(Policy = AuthorizationPolicies.PostAccess)]
public sealed class ClassPostsController(ISender sender) : ControllerBase
{
    private PostActor Actor => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        && id != Guid.Empty ? new(id, User.IsInRole("Admin"), User.IsInRole("Teacher"), User.IsInRole("User"))
        : throw new ClassRuleException("invalid_subject", "Invalid user identity.", 401);

    [HttpGet]
    public Task<PagedResult<PostDto>> List(Guid classId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        sender.Send(new GetClassPostsQuery(classId, Actor, page, pageSize), ct);

    [HttpGet("{postId:guid}")]
    public Task<PostDto> Detail(Guid classId, Guid postId, CancellationToken ct) =>
        sender.Send(new GetPostDetailQuery(classId, Actor, postId), ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid classId, CreatePostRequest body, CancellationToken ct)
    {
        var postId = await sender.Send(new CreatePostCommand(classId, Actor, body.PostType,
            body.Title, body.Content, body.AttachmentIds), ct);
        return CreatedAtAction(nameof(Detail), new { classId, postId }, new { id = postId });
    }

    private async Task<IActionResult> Apply(IRequest<Unit> command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }

    [HttpPut("{postId:guid}")]
    public Task<IActionResult> Update(Guid classId, Guid postId, UpdatePostRequest body, CancellationToken ct) =>
        Apply(new UpdatePostCommand(classId, Actor, postId, body.Title, body.Content), ct);

    [HttpDelete("{postId:guid}")]
    public Task<IActionResult> Delete(Guid classId, Guid postId, CancellationToken ct) =>
        Apply(new DeletePostCommand(classId, Actor, postId), ct);

    [HttpPut("{postId:guid}/pin")]
    public Task<IActionResult> Pin(Guid classId, Guid postId, PostPinRequest body, CancellationToken ct) =>
        Apply(new SetPostPinCommand(classId, Actor, postId, body.IsPinned), ct);

    [HttpPut("{postId:guid}/reply-permission")]
    public Task<IActionResult> Permission(Guid classId, Guid postId, PostPermissionRequest body, CancellationToken ct) =>
        Apply(new UpdatePostReplyPermissionCommand(classId, Actor, postId, body.AllowReplies), ct);

    [HttpGet("{postId:guid}/replies")]
    public Task<PagedResult<PostReplyDto>> Replies(Guid classId, Guid postId, CancellationToken ct,
        int page = 1, int pageSize = 20) =>
        sender.Send(new GetPostRepliesQuery(classId, Actor, postId, page, pageSize), ct);

    [HttpPost("{postId:guid}/replies")]
    public async Task<IActionResult> Reply(Guid classId, Guid postId, PostReplyRequest body, CancellationToken ct)
    {
        var id = await sender.Send(new CreatePostReplyCommand(classId, Actor, postId, body.Content), ct);
        return StatusCode(201, new { id });
    }

    [HttpPut("{postId:guid}/replies/{replyId:guid}")]
    public Task<IActionResult> EditReply(Guid classId, Guid postId, Guid replyId, PostReplyRequest body, CancellationToken ct) =>
        Apply(new UpdatePostReplyCommand(classId, Actor, postId, replyId, body.Content), ct);

    [HttpDelete("{postId:guid}/replies/{replyId:guid}")]
    public Task<IActionResult> DeleteReply(Guid classId, Guid postId, Guid replyId, CancellationToken ct) =>
        Apply(new DeletePostReplyCommand(classId, Actor, postId, replyId), ct);

    [HttpPut("{postId:guid}/heart")]
    public Task<PostHeartDto> AddHeart(Guid classId, Guid postId, CancellationToken ct) =>
        sender.Send(new AddPostHeartCommand(classId, Actor, postId), ct);

    [HttpDelete("{postId:guid}/heart")]
    public Task<PostHeartDto> RemoveHeart(Guid classId, Guid postId, CancellationToken ct) =>
        sender.Send(new RemovePostHeartCommand(classId, Actor, postId), ct);

    [HttpPost("uploads")]
    [RequestSizeLimit(55_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55_000_000)]
    public async Task<PostFileDto> Upload(Guid classId, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await sender.Send(new UploadPostAttachmentCommand(classId, Actor, file.FileName,
            file.ContentType, file.Length, stream), ct);
    }

    [HttpDelete("uploads/{attachmentId:guid}")]
    public Task<IActionResult> Discard(Guid classId, Guid attachmentId, CancellationToken ct) =>
        Apply(new DiscardPostAttachmentCommand(classId, Actor, attachmentId), ct);

    [HttpDelete("{postId:guid}/attachments/{attachmentId:guid}")]
    public Task<IActionResult> Remove(Guid classId, Guid postId, Guid attachmentId, CancellationToken ct) =>
        Apply(new RemovePostAttachmentCommand(classId, Actor, postId, attachmentId), ct);

    [HttpGet("{postId:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> Download(Guid classId, Guid postId, Guid attachmentId, CancellationToken ct) =>
        Ok(new { url = await sender.Send(new DownloadPostAttachmentQuery(classId, Actor, postId, attachmentId), ct) });
}
