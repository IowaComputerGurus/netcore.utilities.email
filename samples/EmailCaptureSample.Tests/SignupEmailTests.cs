using System.Net;
using System.Net.Http.Json;
using ICG.NetCore.Utilities.Email;
using ICG.NetCore.Utilities.Email.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EmailCaptureSample.Tests;

/// <summary>
///     Trigger -> capture -> verify, with no Resend key anywhere
/// </summary>
public class SignupEmailTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SignupEmailTests(WebApplicationFactory<Program> factory)
    {
        // Capture every email in memory for this test host, whatever the configuration says
        _factory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.UseIcgEmailCapture()));
    }

    [Fact]
    public async Task Signup_ShouldSendTemplatedWelcomeEmail()
    {
        var client = _factory.CreateClient();
        var outbox = _factory.Services.GetRequiredService<IEmailOutbox>();
        await outbox.ClearAsync();

        var response = await client.PostAsJsonAsync("/signup", new SignupRequest("Ada", "ada@example.com"));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var email = await outbox.ShouldHaveSentAsync(new EmailCriteria
        {
            Recipient = "ada@example.com",
            SubjectContains = "Welcome aboard",
            BodyContains = "Hi Ada"
        });
        Assert.Contains("Thanks for signing up", email.HtmlBody);
    }

    [Fact]
    public async Task Signup_WithMissingEmail_ShouldNotSendAnything()
    {
        var client = _factory.CreateClient();
        var outbox = _factory.Services.GetRequiredService<IEmailOutbox>();
        await outbox.ClearAsync();

        var response = await client.PostAsJsonAsync("/signup", new SignupRequest("Ada", ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await outbox.ShouldNotHaveSentAsync();
    }

    [Fact]
    public async Task Signup_WithNoBody_ShouldExplainWhatToSend()
    {
        var client = _factory.CreateClient();
        var outbox = _factory.Services.GetRequiredService<IEmailOutbox>();
        await outbox.ClearAsync();

        var response = await client.PostAsync("/signup", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Send a JSON body", await response.Content.ReadAsStringAsync());
        await outbox.ShouldNotHaveSentAsync();
    }
}
