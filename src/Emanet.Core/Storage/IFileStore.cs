namespace Emanet.Core.Storage;

public interface IFileStore
{
    Task WriteAsync(string id, Stream content, CancellationToken ct = default);

    Task<Stream?> OpenReadAsync(string id, CancellationToken ct = default);

    Task<bool> DeleteAsync(string id, CancellationToken ct = default);
}
