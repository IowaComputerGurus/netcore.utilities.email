using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ICG.NetCore.Utilities.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace NetCore.Utilities.Email.Tests;

public class EmailDeliveryModeResolverTests
{
    private static EmailDeliveryModeResolver Create(EmailDeliveryOptions options, string environment)
    {
        IHostEnvironment env = null;
        if (environment != null)
        {
            var mock = new Mock<IHostEnvironment>();
            mock.Setup(e => e.EnvironmentName).Returns(environment);
            env = mock.Object;
        }

        return new EmailDeliveryModeResolver(Options.Create(options), env);
    }

    [Theory]
    [InlineData("Development", true, EmailDeliveryMode.Live)]
    [InlineData("Development", false, EmailDeliveryMode.Capture)]
    [InlineData("Staging", false, EmailDeliveryMode.Capture)]
    [InlineData("Production", false, EmailDeliveryMode.Live)]
    [InlineData(null, false, EmailDeliveryMode.Live)]
    public void Resolve_LiveMode_AutoCapturesOnlyOutsideProduction(string environment, bool configured,
        EmailDeliveryMode expected)
    {
        var resolver = Create(new EmailDeliveryOptions(), environment);

        Assert.Equal(expected, resolver.Resolve("Test", configured));
    }

    [Fact]
    public void Resolve_ShouldNotAutoCapture_WhenDisabled()
    {
        var resolver = Create(new EmailDeliveryOptions { AutoCaptureWhenUnconfigured = false }, "Development");

        Assert.Equal(EmailDeliveryMode.Live, resolver.Resolve("Test", false));
    }

    [Theory]
    [InlineData(EmailDeliveryMode.Capture)]
    [InlineData(EmailDeliveryMode.CaptureAndLive)]
    [InlineData(EmailDeliveryMode.Redirect)]
    public void Resolve_ShouldThrow_ForNonLiveModeInProduction(EmailDeliveryMode mode)
    {
        var resolver = Create(new EmailDeliveryOptions { Mode = mode, RedirectTo = "a@b.com" }, "Production");

        Assert.Throws<InvalidOperationException>(() => resolver.Resolve("Test", true));
    }

    [Fact]
    public void Resolve_ShouldTreatMissingEnvironmentAsProduction()
    {
        var resolver = Create(new EmailDeliveryOptions { Mode = EmailDeliveryMode.Capture }, null);

        Assert.Throws<InvalidOperationException>(() => resolver.Resolve("Test", true));
    }

    [Fact]
    public void Resolve_ShouldAllowNonLiveModeInProduction_WhenExplicitlyAllowed()
    {
        var resolver = Create(
            new EmailDeliveryOptions { Mode = EmailDeliveryMode.Capture, AllowNonLiveModeInProduction = true },
            "Production");

        Assert.Equal(EmailDeliveryMode.Capture, resolver.Resolve("Test", true));
    }

    [Fact]
    public void Resolve_ShouldThrow_WhenRedirectWithoutAddress()
    {
        var resolver = Create(new EmailDeliveryOptions { Mode = EmailDeliveryMode.Redirect }, "Development");

        Assert.Throws<InvalidOperationException>(() => resolver.Resolve("Test", true));
    }

    [Fact]
    public void Resolve_ShouldHonorExplicitCapture_EvenWhenConfigured()
    {
        var resolver = Create(new EmailDeliveryOptions { Mode = EmailDeliveryMode.Capture }, "Development");

        Assert.Equal(EmailDeliveryMode.Capture, resolver.Resolve("Test", true));
    }
}

public class EmailDeliveryStartupTests
{
    private static ServiceProvider Build(string environment, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => s.Value))
            .Build();
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(environment);
        env.Setup(e => e.ContentRootPath).Returns(Path.GetTempPath());
        var collection = new ServiceCollection();
        collection.AddSingleton(env.Object);
        collection.UseIcgNetCoreUtilitiesEmail(configuration);
        return collection.BuildServiceProvider();
    }

    [Fact]
    public void Options_ShouldDefaultToLive()
    {
        using var services = Build("Production");

        var options = services.GetRequiredService<IOptions<EmailDeliveryOptions>>().Value;

        Assert.Equal(EmailDeliveryMode.Live, options.Mode);
        Assert.True(options.AutoCaptureWhenUnconfigured);
        Assert.Equal(EmailOutboxType.FileSystem, options.OutboxType);
    }

    [Fact]
    public void Options_ShouldFailValidation_ForCaptureInProduction()
    {
        using var services = Build("Production", ("EmailDeliveryOptions:Mode", "Capture"));

        Assert.Throws<OptionsValidationException>(() =>
            services.GetRequiredService<IOptions<EmailDeliveryOptions>>().Value);
    }

    [Fact]
    public void Outbox_ShouldBeInMemory_WhenConfigured()
    {
        using var services = Build("Development", ("EmailDeliveryOptions:OutboxType", "InMemory"));

        Assert.IsType<InMemoryEmailOutbox>(services.GetRequiredService<IEmailOutbox>());
    }

    [Fact]
    public void Outbox_ShouldResolveRelativePathFromContentRoot()
    {
        using var services = Build("Development", ("EmailDeliveryOptions:OutboxPath", "my-outbox"));

        var outbox = Assert.IsType<FileSystemEmailOutbox>(services.GetRequiredService<IEmailOutbox>());

        Assert.Equal(Path.Combine(Path.GetTempPath(), "my-outbox"), outbox.Directory);
    }

    [Fact]
    public void Registration_ShouldBeIdempotent()
    {
        var collection = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        collection.UseIcgNetCoreUtilitiesEmail(configuration);
        collection.UseIcgNetCoreUtilitiesEmail(configuration);

        Assert.Single(collection, d => d.ServiceType == typeof(IEmailOutbox));
        Assert.Single(collection, d => d.ServiceType == typeof(IEmailDeliveryModeResolver));
    }
}

public sealed class EmailOutboxTests : IDisposable
{
    private static readonly string[] ExpectedNewestFirst = { "Three", "Two" };
    private static readonly string[] RedirectTo = { "a@x.com" };
    private static readonly string[] RedirectCc = { "b@x.com" };

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "icg-outbox-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    private static CapturedEmail Sample(string subject, DateTimeOffset? at = null) => new()
    {
        Provider = "Test",
        CapturedAtUtc = at ?? DateTimeOffset.UtcNow,
        From = new CapturedEmailAddress("from@test.com", "From"),
        To = { new CapturedEmailAddress("to@test.com") },
        Subject = subject,
        HtmlBody = "<p>Hello</p>",
        RawContent = "{\"raw\":true}",
        RawContentType = "application/json"
    };

    [Fact]
    public async Task FileSystem_ShouldRoundTripMessage()
    {
        var outbox = new FileSystemEmailOutbox(_directory);
        var email = Sample("Round trip");

        await outbox.SaveAsync(email);
        var result = await outbox.GetAsync(email.Id);

        Assert.NotNull(result);
        Assert.Equal("Round trip", result.Subject);
        Assert.Equal("to@test.com", result.To.Single().Email);
        Assert.Equal("<p>Hello</p>", result.HtmlBody);
        Assert.Equal("{\"raw\":true}", result.RawContent);
    }

    [Fact]
    public async Task FileSystem_ShouldWriteReadableFilesAndGitIgnore()
    {
        var outbox = new FileSystemEmailOutbox(_directory);
        var email = Sample("Files");

        await outbox.SaveAsync(email);
        var files = Directory.GetFiles(_directory).Select(Path.GetFileName).ToList();

        Assert.Contains(".gitignore", files);
        Assert.Contains(files, f => f.EndsWith($"_{email.Id}.json"));
        Assert.Contains(files, f => f.EndsWith($"_{email.Id}.html"));
        Assert.Contains(files, f => f.EndsWith($"_{email.Id}.payload.json"));
    }

    [Fact]
    public async Task FileSystem_ShouldListNewestFirst_AndPrune()
    {
        var outbox = new FileSystemEmailOutbox(_directory, maxMessages: 2);
        var start = DateTimeOffset.UtcNow;

        await outbox.SaveAsync(Sample("One", start));
        await outbox.SaveAsync(Sample("Two", start.AddSeconds(1)));
        await outbox.SaveAsync(Sample("Three", start.AddSeconds(2)));
        var list = await outbox.ListAsync();

        Assert.Equal(ExpectedNewestFirst, list.Select(m => m.Subject));
        Assert.Equal(7, Directory.GetFiles(_directory).Length); // 2 x (json, html, payload) + .gitignore
    }

    [Fact]
    public async Task FileSystem_Clear_ShouldRemoveMessages()
    {
        var outbox = new FileSystemEmailOutbox(_directory);
        await outbox.SaveAsync(Sample("Clear"));

        await outbox.ClearAsync();

        Assert.Empty(await outbox.ListAsync());
    }

    [Theory]
    [InlineData("../evil")]
    [InlineData("")]
    [InlineData(null)]
    public async Task FileSystem_Get_ShouldRejectUnsafeIds(string id)
    {
        var outbox = new FileSystemEmailOutbox(_directory);

        Assert.Null(await outbox.GetAsync(id));
    }

    [Fact]
    public async Task InMemory_ShouldStoreListAndClear()
    {
        var outbox = new InMemoryEmailOutbox();
        var email = Sample("Memory");

        await outbox.SaveAsync(email);

        Assert.Same(email, await outbox.GetAsync(email.Id));
        Assert.Single(await outbox.ListAsync());
        await outbox.ClearAsync();
        Assert.Empty(await outbox.ListAsync());
    }

    [Theory]
    [InlineData("abc-DEF_123", true)]
    [InlineData("has space", false)]
    [InlineData("dot.dot", false)]
    public void IsSafeId_ShouldOnlyAllowFileNameSafeCharacters(string id, bool expected)
    {
        Assert.Equal(expected, FileSystemEmailOutbox.IsSafeId(id));
    }

    [Fact]
    public async Task FileSystem_Save_ShouldRejectUnsafeId()
    {
        var outbox = new FileSystemEmailOutbox(_directory);
        var email = Sample("Unsafe");
        email.Id = "../escape";

        await Assert.ThrowsAsync<ArgumentException>(() => outbox.SaveAsync(email));
    }

    [Fact]
    public void Attachment_FromContent_ShouldComputeSizeAndHash()
    {
        var attachment = CapturedEmailAttachment.FromContent("a.txt", "text/plain", "abc"u8.ToArray());

        Assert.Equal(3, attachment.SizeBytes);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", attachment.Sha256);
    }

    [Fact]
    public void RedirectSubject_ShouldIncludeOriginalRecipients()
    {
        var subject = EmailRedirectHelper.BuildRedirectedSubject("Hi", RedirectTo, RedirectCc);

        Assert.Equal("[Redirected | To: a@x.com | Cc: b@x.com] Hi", subject);
    }
}
