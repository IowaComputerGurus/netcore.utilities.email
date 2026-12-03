using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using ICG.NetCore.Utilities.Email;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace NetCore.Utilities.Email.Tests;

public class EmailOutboxViewerTests
{
    private static async Task<(WebApplication App, HttpClient Client, InMemoryEmailOutbox Outbox)> StartAsync(
        string environment, bool allowOutsideDevelopment = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Services.UseIcgNetCoreUtilitiesEmail(builder.Configuration);
        builder.Services.UseIcgEmailCapture();
        var app = builder.Build();
        app.MapIcgEmailOutbox(configure: o => o.AllowOutsideDevelopment = allowOutsideDevelopment);
        await app.StartAsync();
        return (app, app.GetTestClient(), app.Services.GetRequiredService<InMemoryEmailOutbox>());
    }

    [Fact]
    public async Task Viewer_ShouldNotBeMapped_OutsideDevelopment()
    {
        var (app, client, _) = await StartAsync("Production");
        await using var _app = app;

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/_dev/emails/api/emails")).StatusCode);
    }

    [Fact]
    public async Task Viewer_ShouldBeMapped_OutsideDevelopment_WhenAllowed()
    {
        var (app, client, _) = await StartAsync("Staging", allowOutsideDevelopment: true);
        await using var _app = app;

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_dev/emails/api/emails")).StatusCode);
    }

    [Fact]
    public async Task Viewer_ShouldServeListDetailHtmlRawAndClear()
    {
        var (app, client, outbox) = await StartAsync("Development");
        await using var _app = app;
        var email = EmailTestingTests.Email("<b>Reset</b> your password", body: "<script>alert(1)</script><p>Hi</p>");
        email.RawContent = "{\"raw\":true}";
        email.RawContentType = "application/json";
        await outbox.SaveAsync(email);

        var index = await client.GetStringAsync("/_dev/emails");
        Assert.Contains("&lt;b&gt;Reset&lt;/b&gt; your password", index);
        Assert.DoesNotContain("<b>Reset</b>", index);

        var list = await client.GetStringAsync("/_dev/emails/api/emails");
        Assert.Contains($"\"id\": \"{email.Id}\"", list);

        var detail = await client.GetStringAsync($"/_dev/emails/{email.Id}");
        Assert.Contains("<iframe sandbox", detail);

        var html = await client.GetAsync($"/_dev/emails/{email.Id}/html");
        var policy = string.Join(";", html.Headers.GetValues("Content-Security-Policy"));
        Assert.StartsWith("sandbox", policy);
        Assert.Contains("script-src 'none'", policy);
        Assert.DoesNotContain("*", policy);
        Assert.Contains("<p>Hi</p>", await html.Content.ReadAsStringAsync());

        Assert.Equal("{\"raw\":true}", await client.GetStringAsync($"/_dev/emails/api/emails/{email.Id}/raw"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/_dev/emails/api/emails/missing")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/_dev/emails/api/emails")).StatusCode);
        Assert.Empty(await outbox.ListAsync());
    }
}
