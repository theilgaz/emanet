using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Emanet.Api.Tests;

public class UploadDownloadTests(EmanetApiFactory factory) : IClassFixture<EmanetApiFactory>
{
    [Fact]
    public async Task RawUpload_RoundTripsContent()
    {
        var client = factory.CreateClient();
        var payload = "merhaba dünya";

        var content = new StringContent(payload, Encoding.UTF8, "text/plain");
        var post = await client.PostAsync("/", content);
        post.EnsureSuccessStatusCode();

        var url = (await post.Content.ReadAsStringAsync()).Trim();
        var path = new Uri(url).AbsolutePath;
        Assert.Matches(@"^/[a-z0-9]{8}$", path);

        var get = await client.GetAsync(path);
        get.EnsureSuccessStatusCode();
        Assert.Equal(payload, await get.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MultipartUpload_RoundTripsFile()
    {
        var client = factory.CreateClient();
        using var form = new MultipartFormDataContent();
        var bytes = Encoding.UTF8.GetBytes("file content here");
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(fileContent, "file", "note.txt");

        var post = await client.PostAsync("/api/upload", form);
        post.EnsureSuccessStatusCode();

        var url = (await post.Content.ReadAsStringAsync()).Trim();
        var get = await client.GetAsync(new Uri(url).AbsolutePath);
        get.EnsureSuccessStatusCode();
        Assert.Equal("file content here", await get.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MissingId_Returns404()
    {
        var client = factory.CreateClient();
        var get = await client.GetAsync("/notfound");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var client = factory.CreateClient();
        var get = await client.GetAsync("/health");
        get.EnsureSuccessStatusCode();
    }
}
