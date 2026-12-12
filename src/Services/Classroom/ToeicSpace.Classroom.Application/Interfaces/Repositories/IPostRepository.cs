using ToeicSpace.Classroom.Application.Common.Pagination;
using ToeicSpace.Classroom.Application.DTOs.Posts;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Interfaces.Repositories;

public interface IPostRepository
{
    Task<bool> ExistsClassAsync(Guid classId, CancellationToken ct);
    Task<ClassPost?> FindAsync(Guid classId, Guid id, CancellationToken ct);
    Task<ClassPostReply?> ReplyAsync(Guid postId, Guid id, CancellationToken ct);
    Task<List<ClassPostAttachment>> FilesAsync(Guid postId, CancellationToken ct);
    Task<List<ClassPostAttachment>> PendingAsync(Guid classId, Guid userId, Guid[] ids, CancellationToken ct);
    void Add(ClassPost post);
    void Add(ClassPostReply reply);
    void Add(ClassPostAttachment file);
    Task<PagedResult<PostDto>> ReadAsync(Guid classId, Guid? postId, Guid userId, int page, int size, CancellationToken ct);
    Task<PagedResult<PostReplyDto>> RepliesAsync(Guid postId, int page, int size, CancellationToken ct);
    Task<PostHeartDto> SetHeartAsync(Guid classId, Guid postId, Guid userId, bool add, CancellationToken ct);
}
