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

## AI agent demo

The sample is set up so an AI coding agent can build and verify email features with no Resend key:

| File | Used by |
| --- | --- |
| `EmailCaptureSample/.mcp.json` | Claude Code |
| `EmailCaptureSample/.vscode/mcp.json` | VS Code / GitHub Copilot agent mode |
| `EmailCaptureSample/AGENTS.md` (+ `CLAUDE.md`, which imports it) | Agent instructions: the run → trigger → verify loop, and the rules (never add a key) |

Both MCP configs start the `icg-email-outbox` server with `dnx` (.NET 10 SDK). Nothing to install.

**Setup:** open `samples/EmailCaptureSample` as the folder or workspace (`claude` from that folder, or `code samples/EmailCaptureSample`) and approve the MCP server when prompted. In VS Code, check that `icg-email-outbox` is running under **MCP: List Servers** and that its tools are enabled in the agent's tool picker.

### Demo 1: "What did we just send?" (1 minute)

Send a sign-up from `EmailCaptureSample.http`, then ask:

> What was the last email the app sent? Who was it to, and what did it say?

The agent calls `get_email latest` and answers from the captured message, including the template and the ` (Development)` subject suffix. It doesn't need to open a browser or ask you for a key.

### Demo 2: Build a feature end to end (5–10 minutes)

> Add a `POST /password-reset` endpoint that emails a reset link to the given address. Add a test, then run the app, call the endpoint and confirm the email is right.

A good run looks like this:
1. The agent writes the endpoint and a `ShouldHaveSentAsync` test.
2. It runs `dotnet test`.
3. It starts the app, calls `clear_outbox`, then `curl`s the endpoint.
4. It calls `get_email latest` and checks the recipient, subject and that the link is in the body.

This is the loop that normally stops at "I can't verify the email without credentials".

### Demo 3: Review and improve content (5 minutes)

> Review the welcome email as a recipient would see it. Improve the copy and make the template more accessible, then send a new one and show me what changed.

The agent reads the rendered HTML with `get_email_html`, edits `Templates/Default.html` and the body, sends again, and compares the two captured messages.

### When the MCP server earns its place

- **Interactive agent work:** building, debugging or reviewing anything that sends email, where the agent needs to see the real rendered result.
- **Exploring an unfamiliar codebase:** "which actions send email, and what do they look like?"
- **Not a replacement for tests.** In CI, assert with `ICG.NetCore.Utilities.Email.Testing` (as `EmailCaptureSample.Tests` does). The MCP server is for the agent's inner loop, not for gating builds.
