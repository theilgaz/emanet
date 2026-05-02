namespace Emanet.Core.Configuration;

public sealed class EmanetOptions
{
    public const string SectionName = "Emanet";

    public StorageOptions Storage { get; set; } = new();
    public ExpirationOptions Expiration { get; set; } = new();
    public AuthOptions Auth { get; set; } = new();
    public IdOptions Id { get; set; } = new();
    public RateLimitOptions RateLimit { get; set; } = new();
}

public sealed class StorageOptions
{
    public string Path { get; set; } = "./data/uploads";
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
}

public sealed class ExpirationOptions
{
    public TimeSpan Default { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan Max { get; set; } = TimeSpan.FromDays(30);
    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromMinutes(15);
}

public sealed class AuthOptions
{
    public bool UploadRequiresKey { get; set; }
    public List<string> AdminKeys { get; set; } = [];
    public List<string> UploadKeys { get; set; } = [];
}

public sealed class IdOptions
{
    public int Length { get; set; } = 8;
    public string Alphabet { get; set; } = "abcdefghijkmnpqrstuvwxyz23456789";
}

public sealed class RateLimitOptions
{
    public int UploadsPerMinutePerIp { get; set; } = 10;
}
