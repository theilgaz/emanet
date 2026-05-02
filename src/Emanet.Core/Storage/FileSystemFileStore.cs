using Emanet.Core.Configuration;
using Microsoft.Extensions.Options;

namespace Emanet.Core.Storage;

public sealed class FileSystemFileStore : IFileStore
{
    private readonly string _root;

    public FileSystemFileStore(IOptions<EmanetOptions> options)
    {
        _root = Path.GetFullPath(options.Value.Storage.Path);
        Directory.CreateDirectory(_root);
    }

    public async Task WriteAsync(string id, Stream content, CancellationToken ct = default)
    {
        var path = Resolve(id);
        await using var fs = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);
        await content.CopyToAsync(fs, ct);
    }

    public Task<Stream?> OpenReadAsync(string id, CancellationToken ct = default)
    {
        var path = Resolve(id);
        if (!File.Exists(path)) return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        var path = Resolve(id);
        if (!File.Exists(path)) return Task.FromResult(false);
        File.Delete(path);
        return Task.FromResult(true);
    }

    private string Resolve(string id)
    {
        // id is generated from a constrained alphabet, but we still defend
        // against traversal in case a caller passes user input here.
        if (string.IsNullOrEmpty(id) || id.Contains('/') || id.Contains('\\') || id.Contains(".."))
            throw new ArgumentException("Invalid id", nameof(id));
        return Path.Combine(_root, id);
    }
}
