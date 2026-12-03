# Email Capture Sample

A minimal ASP.NET Core app that shows the secret-free email loop end to end, for people and AI coding agents:

**trigger → capture → verify**

It uses the Resend provider, but the code is identical for SendGrid or SMTP. Only the registration call and the options section name change.

| Project | Shows |
| --- | --- |
| `EmailCaptureSample` | A `POST /signup` endpoint that sends a templated welcome email, plus the `/_dev/emails` viewer |
| `EmailCaptureSample.Tests` | Integration tests using `UseIcgEmailCapture()` and `ShouldHaveSentAsync(...)` |

Open `samples/EmailCaptureSample.sln` to work with both projects. It is separate from `src/NetCore Utilities Email.sln` on purpose: the sample consumes the **published** NuGet packages, exactly as an application would, so it isn't built by the library CI. Building it there would also need each release to be on NuGet before it could build.

There is no API key anywhere. In Development, `appsettings.Development.json` sets `EmailDeliveryOptions:Mode` to `Capture`. Even without that setting, a missing `ResendServiceOptions:ResendApiKey` outside Production would capture automatically.

## Run it

```bash
cd samples/EmailCaptureSample
dotnet run -- --environment Development
```

Capture only applies outside Production, so the sample needs the Development environment. A plain `dotnet run` (no launch profile) starts in Production. There, the viewer isn't mapped and the missing key is reported as an error instead of being silently captured, which is the production-safety rule working as designed.

Then send a sign-up. `EmailCaptureSample/EmailCaptureSample.http` has ready-made requests for Visual Studio, Rider or the VS Code REST Client. From a terminal:

```bash
curl -X POST http://localhost:5080/signup -H "Content-Type: application/json" -d '{"name":"Ada","email":"ada@example.com"}'
```

You can see the "sent" email in three places:

- **Browser:** http://localhost:5080/_dev/emails
- **JSON:** `GET http://localhost:5080/_dev/emails/api/emails`
- **Files:** `samples/EmailCaptureSample/.email-outbox/` contains `*.json` metadata, `*.html` and `*.payload.json`. The folder ignores itself in git.

## Test it

```bash
cd samples
dotnet test EmailCaptureSample.sln
```

The tests swap in an in-memory outbox and assert on the email the endpoint produced:

```csharp
_factory = factory.WithWebHostBuilder(builder =>
    builder.ConfigureTestServices(services => services.UseIcgEmailCapture()));

await outbox.ShouldHaveSentAsync(new EmailCriteria
{
    Recipient = "ada@example.com",
    SubjectContains = "Welcome aboard",
    BodyContains = "Hi Ada"
});
```

## Let an AI agent verify it

`EmailCaptureSample/.mcp.json` registers the `icg-email-outbox` MCP server for Claude Code. In VS Code, add the same server to `.vscode/mcp.json` (see the [main README](../README.md#ai-agents-mcp-server-icg-email-outbox)). Open the agent in `samples/EmailCaptureSample` and ask it something like:

> Add a "password changed" email to the app, send one, and confirm the recipient, subject and body are right.

The agent can run the app, call the endpoint, and then use `clear_outbox`, `list_emails` and `get_email latest` to check its own work. It never needs a Resend key.
