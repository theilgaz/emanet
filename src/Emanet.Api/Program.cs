using System.Threading.RateLimiting;
using Emanet.Api.Endpoints;
using Emanet.Api.Workers;
using Emanet.Core.Configuration;
using Emanet.Core.Data;
using Emanet.Core.IdGeneration;
using Emanet.Core.Storage;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, services, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/emanet-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14));

builder.Services.AddOptions<EmanetOptions>()
    .Bind(builder.Configuration.GetSection(EmanetOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<IShortIdGenerator, ShortIdGenerator>();
builder.Services.AddSingleton<IFileStore, FileSystemFileStore>();

var dbPath = ResolveDbPath(builder.Configuration);
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = dbPath,
    Pooling = true,
}.ToString();
builder.Services.AddSingleton<IMetadataRepository>(_ => new SqliteMetadataRepository(connectionString));

builder.Services.AddHostedService<ExpirationCleanupWorker>();

builder.Services.AddProblemDetails();

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
    {
        var emanet = ctx.RequestServices.GetRequiredService<IOptions<EmanetOptions>>().Value;
        var perMinute = emanet.RateLimit.UploadsPerMinutePerIp;

        var isWrite = HttpMethods.IsPost(ctx.Request.Method)
            || HttpMethods.IsPut(ctx.Request.Method)
            || HttpMethods.IsDelete(ctx.Request.Method);
        if (!isWrite || perMinute <= 0)
            return RateLimitPartition.GetNoLimiter("noop");

        var key = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = perMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        });
    });
});

builder.WebHost.ConfigureKestrel((ctx, kestrel) =>
{
    var max = ctx.Configuration.GetValue<long?>("Emanet:Storage:MaxFileSizeBytes") ?? 10 * 1024 * 1024;
    kestrel.Limits.MaxRequestBodySize = max;
});

var app = builder.Build();

await InitializeAsync(app);

app.UseSerilogRequestLogging();
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGroup("").MapUploadEndpoints();
app.MapGroup("").MapDownloadEndpoints();
app.MapGroup("").MapAdminEndpoints();

app.Run();

static string ResolveDbPath(IConfiguration config)
{
    var storage = config["Emanet:Storage:Path"] ?? "./data/uploads";
    var root = Path.GetFullPath(storage);
    var parent = Directory.GetParent(root)?.FullName ?? root;
    Directory.CreateDirectory(parent);
    return Path.Combine(parent, "emanet.db");
}

static async Task InitializeAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var repo = scope.ServiceProvider.GetRequiredService<IMetadataRepository>();
    await repo.InitializeAsync();
}

public partial class Program;
