namespace ToeicSpace.BuildingBlocks.Storage.Abstractions;

public interface IObjectStorageService
{
    Task UploadAsync(
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<string> GenerateUploadUrlAsync(
        string objectKey,
        string contentType,
        TimeSpan expiration,
        CancellationToken cancellationToken = default);

    Task<string> GenerateReadUrlAsync(string objectKey, TimeSpan expiration,
        CancellationToken cancellationToken = default);

    Task<string> GenerateDownloadUrlAsync(string objectKey, string fileName, TimeSpan expiration,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default);
}
