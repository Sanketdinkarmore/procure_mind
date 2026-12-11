using Microsoft.Extensions.Configuration;
using ProcureMind.Application.Common;

namespace ProcureMind.Infrastructure.Files;

public class LocalFileStorage : IFileStorage
{
    private readonly string _rootPath;

    public LocalFileStorage(IConfiguration configuration)
    {
        _rootPath = configuration["Storage:RootPath"] ?? configuration["Storage:Local:RootPath"];
        if (string.IsNullOrWhiteSpace(_rootPath))
        {
            _rootPath = Path.Combine(AppContext.BaseDirectory, "storage");
        }

        if (!Path.IsPathRooted(_rootPath))
        {
            _rootPath = Path.Combine(Directory.GetCurrentDirectory(), _rootPath);
        }

        Directory.CreateDirectory(_rootPath);
    }

    public async Task StoreAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(key);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var target = File.Create(path);
        await content.CopyToAsync(target, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(key);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        return Task.FromResult<Stream?>(File.OpenRead(path));
    }

    public bool Exists(string key) => File.Exists(ResolvePath(key));

    private string ResolvePath(string key)
    {
        var normalized = key.Replace('/', Path.DirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(_rootPath, normalized));
        var root = Path.GetFullPath(_rootPath);

        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !string.Equals(path, root, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid storage key.");
        }

        return path;
    }
}