using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Emanet.Api.Tests;

public sealed class EmanetApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private string? _root;

    public string DataRoot => _root ?? throw new InvalidOperationException("Factory not initialized");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _root ??= Path.Combine(Path.GetTempPath(), "emanet-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        builder.UseEnvironment("Testing");
        builder.UseSetting("Emanet:Storage:Path", Path.Combine(_root, "uploads"));
        builder.UseSetting("Emanet:RateLimit:UploadsPerMinutePerIp", "0");
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        if (_root is not null && Directory.Exists(_root))
        {
            try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
        }
    }
}
