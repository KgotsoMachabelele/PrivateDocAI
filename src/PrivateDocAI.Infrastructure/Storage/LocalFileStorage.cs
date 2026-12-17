using Microsoft.Extensions.Configuration;
using PrivateDocAI.Application;

namespace PrivateDocAI.Infrastructure.Storage;

/// <summary>Stores uploads in a local folder (Storage:RootPath in appsettings).</summary>
public class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IConfiguration config)
    {
        _root = Path.GetFullPath(config["Storage:RootPath"] ?? "storage");
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(Stream content, string fileName, CancellationToken ct = default)
    {
        var safeName = Path.GetFileName(fileName);
        var relative = Path.Combine(DateTime.UtcNow.ToString("yyyy-MM"), $"{Guid.NewGuid():N}_{safeName}");
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        await using var file = File.Create(full);
        await content.CopyToAsync(file, ct);
        return relative;
    }

    public Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default)
        => Task.FromResult<Stream>(File.OpenRead(Resolve(storagePath)));

    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        var full = Resolve(storagePath);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    // Blocks paths like "..\..\Windows" from escaping the storage folder.
    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Invalid storage path.");
        return full;
    }
}
