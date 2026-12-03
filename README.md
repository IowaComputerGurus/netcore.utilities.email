# NetCore.Utilities.Email ![](https://img.shields.io/github/license/iowacomputergurus/netcore.utilities.email.svg)

![Build Status](https://github.com/IowaComputerGurus/netcore.utilities.email/actions/workflows/ci-build.yml/badge.svg)

![](https://img.shields.io/nuget/v/icg.netcore.utilities.email.svg) ![](https://img.shields.io/nuget/dt/icg.netcore.utilities.email.svg)

This is a base library to provide utilities for working with email in .NET 10. This project is used by more concrete implementations such as NetCore.Utilities.Email.Smtp.

## Breaking Changes (Version 7.0)

Starting with version 7.0, all `IEmailService` methods have been converted to asynchronous operations.

## Installation
Standard installation via NuGet Package Manager
``` powershell
Install-Package ICG.NetCore.Utilities.Email
```

However, it should be noted this is typically added by association from other packages

## Setup
To setup the needed dependency injection items for this library, add the following line in your DI setup.
``` csharp
services.UseIcgNetCoreUtilitiesEmail();
```

You can then configure email templates inside of your applications configuration file.

``` json
{
  "EmailTemplateSettings": {
    "DefaultTemplatePath": "Template.html",
    "AdditionalTemplates": { "SpecialTemplate": "File.html" }
  }
}
```

You may configure as many additional templates as desired.  All paths are relative to the ContentRoot as identified in the IHostingEnvironment value for the currently running application.

## Usage

Inline code documentation is included for usage within the application.

## Template Tokens

The following tokens are utilized in the templating process

* \[SUBJECT\]
* \[PREVIEW\]
* \[CONTENT\]

## Delivery Modes (Secret-Free Development, Testing & AI Agents)

All ICG email providers (SendGrid, Resend, SMTP) share a provider-neutral `EmailDeliveryOptions` configuration section. It lets developers, CI pipelines and AI coding agents run your application **without any provider secrets** while still seeing exactly what would have been sent.

```json
{
  "EmailDeliveryOptions": {
    "Mode": "Capture",
    "OutboxType": "FileSystem",
    "OutboxPath": ".email-outbox"
  }
}
```

| Mode | Behavior |
| --- | --- |
| `Live` (default) | Messages are delivered by the provider, exactly as before |
| `Capture` | Messages are **not** delivered; they are written to the outbox. No secrets required |
| `CaptureAndLive` | Messages are written to the outbox **and** delivered |
| `Redirect` | Messages are delivered, but every recipient is replaced by `RedirectTo`; the original recipients are noted in the subject |

The provider's full message pipeline (templates, tokens, environment suffix, attachments) still runs in every mode, so what you capture is what would be sent.

### The outbox

With the default `FileSystem` outbox each message is written to `OutboxPath` (relative to the content root) as:

* `{timestamp}_{id}.json` - metadata: from, to, cc, bcc, reply-to, subject, attachments, provider
* `{timestamp}_{id}.html` - the rendered HTML body; open it in a browser
* `{timestamp}_{id}.eml` / `.payload.json` - the provider-native message

A `.gitignore` is created in the folder automatically so captured messages are never committed. Use `"OutboxType": "InMemory"` for automated tests, and resolve `IEmailOutbox` to inspect messages.

### Automatic capture outside Production

`AutoCaptureWhenUnconfigured` (default `true`) means that when the application is **not** running in Production and the provider's secret (API key, SMTP server, etc.) is missing, messages are captured instead of failing, and a warning is logged. Simply leave the secret out of `appsettings.Development.json` / user secrets and everything works.

### Production safety

* Automatic capture **never** happens in Production. ASP.NET Core treats an unset environment as Production, so a missing `ASPNETCORE_ENVIRONMENT` / `DOTNET_ENVIRONMENT` fails safe.
* If `Mode` is anything other than `Live` while running in Production, the application **fails at startup** with a clear message. To intentionally use a non-live mode in Production (for example, `Redirect` on a production-like staging slot) you must also set `"AllowNonLiveModeInProduction": true`.
* The effective mode is logged as a warning whenever it is not `Live`.

| Setting | Default | Description |
| --- | --- | --- |
| `Mode` | `Live` | See table above |
| `AutoCaptureWhenUnconfigured` | `true` | Non-production only: capture when the provider is missing its secret |
| `OutboxType` | `FileSystem` | `FileSystem` or `InMemory` |
| `OutboxPath` | `.email-outbox` | Folder for the file system outbox |
| `MaxOutboxMessages` | `500` | Oldest messages are removed beyond this count (0 = unlimited) |
| `RedirectTo` | | Required for `Redirect` |
| `AllowNonLiveModeInProduction` | `false` | Safety switch, see above |

## Testing Without Secrets (`ICG.NetCore.Utilities.Email.Testing`)

```
dotnet add package ICG.NetCore.Utilities.Email.Testing
```

`UseIcgEmailCapture()` forces `Capture` mode with a shared in-memory outbox, so tests never send email and need no provider secrets. It works before or after your provider registration, which makes it a one-liner in `WebApplicationFactory`:

```csharp
public class SignupTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Signup_SendsWelcomeEmail()
    {
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.UseIcgEmailCapture()));
        await app.CreateClient().PostAsJsonAsync("/signup", new { Email = "ada@example.com" });

        var outbox = app.Services.GetRequiredService<IEmailOutbox>();
        var email = await outbox.ShouldHaveSentAsync(recipient: "ada@example.com", subjectContains: "Welcome");
        Assert.Contains("Confirm your account", email.HtmlBody);
    }
}
```

Available assertions: `ShouldHaveSentAsync`, `ShouldNotHaveSentAsync`, `ShouldHaveSentCountAsync` and `LastAsync`, plus `EmailCriteria` for custom predicates. Failures throw `EmailAssertionException` listing everything that **was** captured. The exception isn't tied to a test framework.

## Captured Email Viewer (`ICG.NetCore.Utilities.Email.AspNetCore`)

```
dotnet add package ICG.NetCore.Utilities.Email.AspNetCore
```

```csharp
app.MapIcgEmailOutbox(); // "/_dev/emails" - only mapped in Development
```

| Endpoint | Purpose |
| --- | --- |
| `GET /_dev/emails` | HTML list of captured emails |
| `GET /_dev/emails/{id}` | Detail page with a sandboxed preview |
| `GET /_dev/emails/{id}/html` | The rendered HTML body (served with a `sandbox` CSP) |
| `GET /_dev/emails/api/emails?take=50` | JSON list (for `curl`, scripts and AI agents) |
| `GET /_dev/emails/api/emails/{id}` | JSON detail |
| `GET /_dev/emails/api/emails/{id}/raw` | Provider-native payload (`.eml` / JSON) |
| `DELETE /_dev/emails/api/emails` | Clear the outbox |

The endpoints have no authentication and are not mapped outside Development unless you opt in with `MapIcgEmailOutbox(configure: o => o.AllowOutsideDevelopment = true)`. Captured HTML is always rendered sandboxed.

## AI Agents: MCP Server (`icg-email-outbox`)

`ICG.NetCore.Utilities.Email.OutboxMcp` is a [Model Context Protocol](https://modelcontextprotocol.io) server, shipped as a `dotnet tool`. It lets AI coding agents (Claude Code, GitHub Copilot, Cursor, ...) inspect captured emails directly.

| Tool | Purpose |
| --- | --- |
| `get_outbox_info` | Which outbox folders are being read and how many emails each holds |
| `list_emails` | Newest first; filter by recipient or subject |
| `get_email` | Full metadata and bodies (`latest` works as an id) |
| `get_email_html` | Just the rendered HTML |
| `get_email_raw` | The `.eml` / provider JSON payload |
| `search_emails` | Search subject, bodies, addresses and attachment names |
| `clear_outbox` | Delete captured emails (marked destructive) |

With .NET 10, nothing needs installing: `dnx` runs the tool on demand. Claude Code (`.mcp.json` at the repository root):

```json
{
  "mcpServers": {
    "icg-email-outbox": { "command": "dnx", "args": ["ICG.NetCore.Utilities.Email.OutboxMcp", "--yes"] }
  }
}
```

VS Code / GitHub Copilot (`.vscode/mcp.json`):

```json
{
  "servers": {
    "icg-email-outbox": { "type": "stdio", "command": "dnx", "args": ["ICG.NetCore.Utilities.Email.OutboxMcp", "--yes"] }
  }
}
```

Or install it once with `dotnet tool install -g ICG.NetCore.Utilities.Email.OutboxMcp` and use `icg-email-outbox` as the command.

The package also ships a `.mcp/server.json` manifest, so its NuGet.org page has an **MCP Server** tab with ready-to-copy client configuration.

By default the server discovers every `.email-outbox` folder under its working directory (skipping `bin`, `obj`, `node_modules` and similar) on each call. That covers multi-project solutions, and outboxes created after the server started. To point it at specific folders, pass `--outbox <path>` (repeatable) or set `ICG_EMAIL_OUTBOX`.

A typical agent loop: `clear_outbox`, then trigger the feature (run a test, `curl` an endpoint), then `list_emails`, then `get_email` to verify recipients, subject and content.

### When and how to set it up

- **Use it for the agent's inner loop.** Turn it on when an agent builds, debugs or reviews anything that sends email and needs to see the real rendered result. For CI, use `ICG.NetCore.Utilities.Email.Testing` assertions instead.
- **Commit the config with the repository** (`.mcp.json`, `.vscode/mcp.json`) so every developer and agent gets it, and add an `AGENTS.md` line telling agents to verify email with it instead of asking for keys. The [sample](samples/README.md#ai-agent-demo) shows the full setup, plus demo prompts.
- **Pin a version** (`ICG.NetCore.Utilities.Email.OutboxMcp@10.1.1`) if you want reproducible behavior. Unpinned, it uses the latest release.
- **Scope:** it only reads `.email-outbox` folders on the local machine. It makes no network calls and holds no secrets. The one destructive tool, `clear_outbox`, is marked destructive, so MCP clients can ask for confirmation before running it.
- **Where it runs:** launch the agent from the solution or app folder. The server discovers outboxes up to 5 levels below its working directory. For anything else, pass `--outbox <path>` or set `ICG_EMAIL_OUTBOX`.

## Sample

[`samples/`](samples/README.md) contains a small ASP.NET Core app and its tests that walk through the whole loop: trigger an email, capture it, and verify it with the viewer, the test assertions or the MCP server. It runs with no provider secrets.

## Related Projects

ICG has a number of other related projects as well

* [AspNetCore.Utilities](https://www.github.com/iowacomputergurus/aspnetcore.utilities)
* [NetCore.Utilities.Email.Smtp](https://www.github.com/iowacomputergurus/netcore.utilities.email.smtp)
* [NetCore.Utilities.Spreadsheet](https://www.github.com/iowacomputergurus/netcore.utilities.spreadsheet)
* [NetCore.Utilities.UnitTesting](https://www.github.com/iowacomputergurus/netcore.utilities.unittesting)
