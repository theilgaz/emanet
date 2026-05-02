namespace Emanet.Core.Models;

public readonly record struct UploadResult(
    string Id,
    long Size,
    DateTimeOffset? ExpiresAt);
