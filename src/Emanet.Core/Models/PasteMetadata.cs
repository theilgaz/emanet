namespace Emanet.Core.Models;

public sealed class PasteMetadata
{
    public required string Id { get; init; }
    public string? OriginalName { get; init; }
    public required string ContentType { get; init; }
    public required long Size { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}
