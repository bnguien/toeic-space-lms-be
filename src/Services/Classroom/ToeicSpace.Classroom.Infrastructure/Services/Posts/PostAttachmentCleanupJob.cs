using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Infrastructure.Persistence;

namespace ToeicSpace.Classroom.Infrastructure.Services;

public sealed class PostAttachmentCleanupJob(ClassroomDbContext db, IObjectStorageService storage,
    ILogger<PostAttachmentCleanupJob> logger)
{
    public async Task ScanAsync(CancellationToken ct)
    {
        if (!db.PublishPosts) return;
        var cutoff = DateTime.UtcNow.AddDays(-1);
        var files = await db.ClassPostAttachments
            .Where(x => x.Status == "Removed" || (x.PostId == null && x.CreatedAt <= cutoff))
            .OrderBy(x => x.CreatedAt).Take(100).ToListAsync(ct);
        foreach (var file in files)
        {
            // Commit the exclusive claim before touching R2. A concurrent binding invalidates it.
            if (file.Status != "Removed")
            {
                file.Status = "Removed";
                try { await db.SaveChangesAsync(ct); }
                catch (DbUpdateConcurrencyException) { db.Entry(file).State = EntityState.Detached; continue; }
            }
            try { await storage.DeleteAsync(file.ObjectKey, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Will retry cleanup of post attachment {AttachmentId}", file.Id);
                continue;
            }
            db.Remove(file);
            await db.SaveChangesAsync(ct);
        }
    }
}
