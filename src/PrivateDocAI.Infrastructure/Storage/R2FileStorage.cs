using System.ComponentModel.DataAnnotations;
using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using PrivateDocAI.Application;

namespace PrivateDocAI.Infrastructure.Storage;

/// <summary>Settings for the "R2" section in appsettings. Keep the keys in user-secrets or env vars.</summary>
public class R2Options
{
    /// <summary>Cloudflare account ID (Dashboard → R2 → Overview).</summary>
    [Required] public string AccountId { get; set; } = string.Empty;

    /// <summary>R2 API token Access Key ID (R2 → Manage API tokens).</summary>
    [Required] public string AccessKeyId { get; set; } = string.Empty;

    /// <summary>R2 API token Secret Access Key.</summary>
    [Required] public string SecretAccessKey { get; set; } = string.Empty;

    [Required] public string BucketName { get; set; } = string.Empty;

    /// <summary>Optional folder inside the bucket, e.g. "uploads".</summary>
    public string? KeyPrefix { get; set; }

    /// <summary>Optional override; defaults to https://{AccountId}.r2.cloudflarestorage.com.
    /// Use https://{AccountId}.eu.r2.cloudflarestorage.com for EU-jurisdiction buckets.</summary>
    public string? ServiceUrl { get; set; }
}

/// <summary>Stores uploads in a Cloudflare R2 bucket through its S3-compatible API.</summary>
public class R2FileStorage : IFileStorage, IDisposable
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucket;
    private readonly string _prefix;

    public R2FileStorage(IOptions<R2Options> options)
    {
        var opt = options.Value;
        _bucket = opt.BucketName;
        _prefix = string.IsNullOrWhiteSpace(opt.KeyPrefix) ? string.Empty : opt.KeyPrefix.Trim('/') + "/";

        var config = new AmazonS3Config
        {
            ServiceURL = string.IsNullOrWhiteSpace(opt.ServiceUrl)
                ? $"https://{opt.AccountId}.r2.cloudflarestorage.com"
                : opt.ServiceUrl,
            AuthenticationRegion = "auto",
            ForcePathStyle = true,
            // R2 does not support every checksum mode the newer AWS SDKs send by default.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        _s3 = new AmazonS3Client(new BasicAWSCredentials(opt.AccessKeyId, opt.SecretAccessKey), config);
    }

    public async Task<string> SaveAsync(Stream content, string fileName, CancellationToken ct = default)
    {
        var safeName = Path.GetFileName(fileName);
        var storagePath = $"{DateTime.UtcNow:yyyy-MM}/{Guid.NewGuid():N}_{safeName}";

        // PutObject needs a known length; request bodies are not always seekable.
        Stream body = content;
        string? tempFile = null;
        if (!content.CanSeek)
        {
            tempFile = Path.GetTempFileName();
            body = new FileStream(tempFile, FileMode.Create, FileAccess.ReadWrite, FileShare.None,
                81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
            await content.CopyToAsync(body, ct);
            body.Position = 0;
        }

        try
        {
            await _s3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = _bucket,
                Key = ToKey(storagePath),
                InputStream = body,
                AutoCloseStream = false,
                DisablePayloadSigning = true, // R2 rejects streaming-signed payloads
                ContentType = "application/octet-stream",
            }, ct);
        }
        finally
        {
            if (tempFile is not null) await body.DisposeAsync();
        }

        return storagePath;
    }

    /// <summary>Returns the object's body stream; dispose it to release the HTTP connection.</summary>
    public async Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default)
    {
        try
        {
            var response = await _s3.GetObjectAsync(_bucket, ToKey(storagePath), ct);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException($"Stored file not found: {storagePath}", storagePath, ex);
        }
    }

    // S3/R2 DeleteObject succeeds even when the key does not exist, matching LocalFileStorage.
    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
        => _s3.DeleteObjectAsync(_bucket, ToKey(storagePath), ct);

    public void Dispose() => _s3.Dispose();

    private string ToKey(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("Storage path is required.", nameof(storagePath));
        return _prefix + storagePath.Replace('\\', '/').TrimStart('/');
    }
}
