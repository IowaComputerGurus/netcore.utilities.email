using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace NetCore.Utilities.Email.Tests;

/// <summary>
///     Guards the .mcp/server.json manifest that NuGet.org reads to list the outbox MCP server
/// </summary>
public class McpServerManifestTests
{
    private static JsonElement LoadManifest()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "NetCore Utilities Email.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);

        var path = Path.Combine(directory.FullName, "NetCore.Utilities.Email.OutboxMcp", ".mcp", "server.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }

    [Fact]
    public void Manifest_ShouldDescribeTheNuGetPackage()
    {
        var manifest = LoadManifest();
        var package = manifest.GetProperty("packages").EnumerateArray()
            .Single(p => p.GetProperty("registryType").GetString() == "nuget");

        Assert.Equal("ICG.NetCore.Utilities.Email.OutboxMcp", package.GetProperty("identifier").GetString());
        Assert.Equal("stdio", package.GetProperty("transport").GetProperty("type").GetString());
        Assert.True(manifest.GetProperty("description").GetString()!.Length <= 100);
    }

    [Fact]
    public void Manifest_ShouldUseVersionPlaceholderStampedAtPackTime()
    {
        var manifest = LoadManifest();
        var package = manifest.GetProperty("packages").EnumerateArray().Single();

        Assert.Equal("0.0.0-dev", manifest.GetProperty("version").GetString());
        Assert.Equal("0.0.0-dev", package.GetProperty("version").GetString());
    }

    [Fact]
    public void Manifest_ShouldDeclareOptionalOutboxEnvironmentVariable()
    {
        var package = LoadManifest().GetProperty("packages").EnumerateArray().Single();
        var variable = package.GetProperty("environmentVariables").EnumerateArray().Single();

        Assert.Equal("ICG_EMAIL_OUTBOX", variable.GetProperty("name").GetString());
        Assert.False(variable.GetProperty("isRequired").GetBoolean());
        Assert.False(variable.GetProperty("isSecret").GetBoolean());
    }
}
