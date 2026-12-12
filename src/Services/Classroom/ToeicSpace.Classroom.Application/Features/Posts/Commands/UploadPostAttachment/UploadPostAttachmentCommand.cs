using ToeicSpace.Classroom.Application.DTOs.Posts;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UploadPostAttachment;

public sealed record UploadPostAttachmentCommand(Guid ClassId, PostActor Actor, string FileName, string ContentType, long SizeBytes, Stream Content) : IRequest<PostFileDto>;
