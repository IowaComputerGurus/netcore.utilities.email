using System;
using System.Linq;
using System.Threading.Tasks;
using ICG.NetCore.Utilities.Email;
using ICG.NetCore.Utilities.Email.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace NetCore.Utilities.Email.Tests;

public class EmailTestingTests
{
    internal static CapturedEmail Email(string subject, string to = "to@test.com", string body = "<p>Hello</p>",
        string attachment = null)
    {
        var email = new CapturedEmail
        {
            Provider = "Test",
            From = new CapturedEmailAddress("from@test.com"),
            To = { new CapturedEmailAddress(to) },
            Subject = subject,
            HtmlBody = body
        };
        if (attachment != null)
            email.Attachments.Add(new CapturedEmailAttachment { FileName = attachment });
        return email;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UseIcgEmailCapture_ShouldForceCaptureWithSharedInMemoryOutbox(bool beforeProvider)
    {
        var collection = new ServiceCollection();
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns("Production");
        collection.AddSingleton(env.Object);
        var configuration = new ConfigurationBuilder().Build();
        if (beforeProvider) collection.UseIcgEmailCapture();
        collection.UseIcgNetCoreUtilitiesEmail(configuration);
        if (!beforeProvider) collection.UseIcgEmailCapture();
        using var services = collection.BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<EmailDeliveryOptions>>().Value;
        var resolver = services.GetRequiredService<IEmailDeliveryModeResolver>();

        Assert.Equal(EmailDeliveryMode.Capture, options.Mode);
        Assert.Equal(EmailDeliveryMode.Capture, resolver.Resolve("Test", true));
        Assert.Same(services.GetRequiredService<InMemoryEmailOutbox>(), services.GetRequiredService<IEmailOutbox>());
    }

    [Fact]
    public async Task ShouldHaveSent_ShouldReturnNewestMatch()
    {
        var outbox = new InMemoryEmailOutbox();
        await outbox.SaveAsync(Email("Welcome", attachment: "terms.pdf"));
        await outbox.SaveAsync(Email("Password reset", body: "<a href='x'>Reset</a>"));

        var match = await outbox.ShouldHaveSentAsync(recipient: "TO@test.com", subjectContains: "reset", bodyContains: "href");

        Assert.Equal("Password reset", match.Subject);
        Assert.Equal("Welcome", (await outbox.ShouldHaveSentAsync(attachmentName: "terms.pdf")).Subject);
    }

    [Fact]
    public async Task ShouldHaveSent_ShouldDescribeCapturedEmails_OnFailure()
    {
        var outbox = new InMemoryEmailOutbox();
        await outbox.SaveAsync(Email("Welcome"));

        var ex = await Assert.ThrowsAsync<EmailAssertionException>(() => outbox.ShouldHaveSentAsync(subjectContains: "Invoice"));

        Assert.Contains("subject containing 'Invoice'", ex.Message);
        Assert.Contains("'Welcome' to to@test.com", ex.Message);
    }

    [Fact]
    public async Task ShouldNotHaveSent_ShouldFail_WhenMatchExists()
    {
        var outbox = new InMemoryEmailOutbox();
        await outbox.ShouldNotHaveSentAsync();
        await outbox.SaveAsync(Email("Welcome", to: "a@test.com"));

        await outbox.ShouldNotHaveSentAsync(recipient: "b@test.com");
        await Assert.ThrowsAsync<EmailAssertionException>(() => outbox.ShouldNotHaveSentAsync(recipient: "a@test.com"));
    }

    [Fact]
    public async Task ShouldHaveSentCount_AndLast()
    {
        var outbox = new InMemoryEmailOutbox();
        await Assert.ThrowsAsync<EmailAssertionException>(() => outbox.LastAsync());
        await outbox.SaveAsync(Email("One"));
        await Task.Delay(5);
        await outbox.SaveAsync(Email("Two"));

        await outbox.ShouldHaveSentCountAsync(2);
        await outbox.ShouldHaveSentCountAsync(1, new EmailCriteria { Predicate = e => e.Subject == "One" });
        await Assert.ThrowsAsync<EmailAssertionException>(() => outbox.ShouldHaveSentCountAsync(3));
        Assert.Equal("Two", (await outbox.LastAsync()).Subject);
    }

    [Fact]
    public void Criteria_ToString_ShouldDescribeSetValues()
    {
        Assert.Equal("any email", new EmailCriteria().ToString());
        Assert.Equal("an email with recipient 'a@b.com', from 'c@d.com'",
            new EmailCriteria { Recipient = "a@b.com", From = "c@d.com" }.ToString());
    }
}
