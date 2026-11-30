using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;

namespace ToeicSpace.BuildingBlocks.Storage.CloudflareR2;

public class R2ObjectStorageService : IObjectStorageService
{
    private readonly IAmazonS3 _s3Client;
    private readonly CloudflareR2Options _options;

    public R2ObjectStorageService(
        IAmazonS3 s3Client,
        IOptions<CloudflareR2Options> options)
    {
        _s3Client = s3Client;
        _options = options.Value;
    }

    public async Task UploadAsync(string objectKey, Stream content, string contentType,
        CancellationToken cancellationToken = default)
    {
        await _s3Client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        }, cancellationToken);
    }

    public Task<string> GenerateUploadUrlAsync(
        string objectKey,
        string contentType,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            Expires = DateTime.UtcNow.Add(expiration),
            ContentType = contentType
        };

        var url = _s3Client.GetPreSignedURL(request);

        return Task.FromResult(url);
    }

    public Task<string> GenerateReadUrlAsync(string objectKey, TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var url = _s3Client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName, Key = objectKey, Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiration)
        });
        return Task.FromResult(url);
    }

    public Task<string> GenerateDownloadUrlAsync(string objectKey, string fileName, TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var safeFileName = Path.GetFileName(fileName);
        var encodedFileName = Uri.EscapeDataString(safeFileName);
        var url = _s3Client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiration),
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = $"attachment; filename*=UTF-8''{encodedFileName}"
            }
        });
        return Task.FromResult(url);
    }

    public async Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default) =>
        await _s3Client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _options.BucketName, Key = objectKey
        }, cancellationToken);
}
