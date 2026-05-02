using Emanet.Core.Configuration;
using Microsoft.Extensions.Options;

namespace Emanet.Api.Middleware;

public static class ApiKeyAuth
{
    public const string HeaderName = "X-Api-Key";
    public const string AdminItemKey = "EmanetAdminAuthorized";
    public const string UploadItemKey = "EmanetUploadAuthorized";

    public static IResult? RequireUpload(HttpContext ctx, IOptions<EmanetOptions> options)
    {
        var auth = options.Value.Auth;
        if (!auth.UploadRequiresKey) return null;

        var presented = ctx.Request.Headers[HeaderName].ToString();
        if (string.IsNullOrEmpty(presented))
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "API key required");

        if (Matches(presented, auth.UploadKeys) || Matches(presented, auth.AdminKeys))
        {
            ctx.Items[UploadItemKey] = true;
            return null;
        }
        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid API key");
    }

    public static IResult? RequireAdmin(HttpContext ctx, IOptions<EmanetOptions> options)
    {
        var auth = options.Value.Auth;
        var presented = ctx.Request.Headers[HeaderName].ToString();
        if (string.IsNullOrEmpty(presented) || !Matches(presented, auth.AdminKeys))
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Admin key required");
        ctx.Items[AdminItemKey] = true;
        return null;
    }

    private static bool Matches(string presented, IReadOnlyList<string> configured)
    {
        foreach (var key in configured)
        {
            if (CryptographicEquals(presented, key)) return true;
        }
        return false;
    }

    private static bool CryptographicEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }
}
