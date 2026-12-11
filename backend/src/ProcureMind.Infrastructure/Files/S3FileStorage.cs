using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Microsoft.Extensions.Configuration;
using ProcureMind.Application.Common;

namespace ProcureMind.Infrastructure.Files;

/// <summary>
/// S3-compatible document storage. Works with MinIO (path-style, plain HTTP) and with
/// AWS S3 by changing the endpoint/credentials.
/// </summary>
public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private readonly IAmazonS3 _client;
    private readonly string _bucket;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private bool _bucketReady;

    public S3FileStorage(IConfiguration configuration)
    {
        var endpoint = configuration["Storage:S3:Endpoint"];
        var accessKey = configuration["Storage:S3:AccessKeyId"];
        var secretKey = configuration["Storage:S3:SecretAccessKey"];

        if (string.IsNullOrWhiteSpace(endpoint)
            || string.IsNullOrWhiteSpace(accessKey)
            || string.IsNullOrWhiteSpace(secretKey))
        {
            throw new InvalidOperationException(
                "S3 storage requires Storage:S3:Endpoint, AccessKeyId and SecretAccessKey.");
        }

        var clientConfig = new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = bool.TryParse(
                configuration["Storage:S3:ForcePathStyle"], out var pathStyle) && pathStyle,
            AuthenticationRegion = configuration["Storage:S3:Region"] ?? "us-east-1"
        };

        _client = new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), clientConfig);
        _bucket = configuration["Storage:S3:Bucket"] ?? "procuremind";
    }

    public async Task StoreAsync(
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketAsync(cancellationToken);

        await _client.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = _bucket,
                Key = NormalizeKey(key),
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false
            },
            cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.GetObjectAsync(_bucket, NormalizeKey(key), cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public bool Exists(string key)
    {
        try
        {
            _client.GetObjectMetadataAsync(_bucket, NormalizeKey(key)).GetAwaiter().GetResult();
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        _bucketLock.Dispose();
    }

    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        if (_bucketReady)
        {
            return;
        }

        await _bucketLock.WaitAsync(cancellationToken);
        try
        {
            if (_bucketReady)
            {
                return;
            }

            if (!await AmazonS3Util.DoesS3BucketExistV2Async(_client, _bucket))
            {
                await _client.PutBucketAsync(
                    new PutBucketRequest { BucketName = _bucket },
                    cancellationToken);
            }

            _bucketReady = true;
        }
        finally
        {
            _bucketLock.Release();
        }
    }

    private static string NormalizeKey(string key) => key.TrimStart('/');
}
