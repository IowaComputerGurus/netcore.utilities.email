using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using ICG.NetCore.Utilities.Email;
using ICG.NetCore.Utilities.Email.OutboxMcp;
using Xunit;

namespace NetCore.Utilities.Email.Tests;

public sealed class OutboxMcpToolsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "icg-mcp-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    private async Task<CapturedEmail> SaveAsync(string relativeFolder, string subject, DateTimeOffset at)
    {
        var email = EmailTestingTests.Email(subject, attachment: "invoice.pdf");
        email.CapturedAtUtc = at;
        email.RawContent = "Subject: " + subject;
        email.RawContentType = "message/rfc822";
        await new FileSystemEmailOutbox(Path.Combine(_root, relativeFolder)).SaveAsync(email);
        return email;
    }

    [Fact]
    public async Task Locator_ShouldDiscoverOutboxes_AndSkipBuildFolders()
    {
        var start = DateTimeOffset.UtcNow;
        await SaveAsync("src/WebApp/.email-outbox", "Web", start);
        await SaveAsync("src/Worker/.email-outbox", "Worker", start.AddSeconds(1));
        await SaveAsync("src/WebApp/bin/Debug/.email-outbox", "Ignored", start);

        var directories = new OutboxLocator(null, _root).GetDirectories();

        Assert.Equal(2, directories.Count);
        Assert.DoesNotContain(directories, d => d.Contains("bin"));
    }

    [Fact]
    public void Locator_ShouldPreferExplicitDirectories()
    {
        var locator = OutboxLocator.FromArguments(new[] { "--outbox", "a", "--outbox=b" }, "c", _root);

        Assert.True(locator.IsExplicit);
        Assert.Equal(new[] { Path.Combine(_root, "a"), Path.Combine(_root, "b"), Path.Combine(_root, "c") },
            locator.GetDirectories());
    }

    [Fact]
    public async Task Tools_ShouldListGetSearchAndClearAcrossOutboxes()
    {
        var start = DateTimeOffset.UtcNow;
        var web = await SaveAsync("WebApp/.email-outbox", "Password reset", start);
        var worker = await SaveAsync("Worker/.email-outbox", "Weekly report", start.AddSeconds(1));
        var tools = new EmailOutboxTools(new OutboxLocator(null, _root));

        using var list = JsonDocument.Parse(await tools.ListEmails());
        Assert.Equal(2, list.RootElement.GetArrayLength());
        Assert.Equal(worker.Id, list.RootElement[0].GetProperty("id").GetString());

        using var filtered = JsonDocument.Parse(await tools.ListEmails(subjectContains: "RESET"));
        Assert.Equal(web.Id, Assert.Single(filtered.RootElement.EnumerateArray()).GetProperty("id").GetString());

        Assert.Contains("\"subject\": \"Weekly report\"", await tools.GetEmail("latest"));
        Assert.Equal("<p>Hello</p>", await tools.GetEmailHtml(web.Id));
        Assert.Equal("Subject: Password reset", await tools.GetEmailRaw(web.Id));
        Assert.StartsWith("No captured email", await tools.GetEmail("missing"));
        Assert.StartsWith("No captured email", await tools.GetEmail("../../etc"));

        using var search = JsonDocument.Parse(await tools.SearchEmails("invoice.pdf"));
        Assert.Equal(2, search.RootElement.GetArrayLength());

        using var info = JsonDocument.Parse(await tools.GetOutboxInfo());
        Assert.Equal(2, info.RootElement.GetProperty("folders").GetArrayLength());

        Assert.Equal("Cleared 2 outbox folder(s).", await tools.ClearOutbox());
        Assert.Equal("[]", await tools.ListEmails());
    }

    [Fact]
    public async Task OutboxInfo_ShouldHint_WhenNothingFound()
    {
        Directory.CreateDirectory(_root);
        var info = await new EmailOutboxTools(new OutboxLocator(null, _root)).GetOutboxInfo();

        Assert.Contains("EmailDeliveryOptions:Mode=Capture", info);
    }
}
