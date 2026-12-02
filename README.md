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

## Related Projects

ICG has a number of other related projects as well

* [AspNetCore.Utilities](https://www.github.com/iowacomputergurus/aspnetcore.utilities)
* [NetCore.Utilities.Email.Smtp](https://www.github.com/iowacomputergurus/netcore.utilities.email.smtp)
* [NetCore.Utilities.Spreadsheet](https://www.github.com/iowacomputergurus/netcore.utilities.spreadsheet)
* [NetCore.Utilities.UnitTesting](https://www.github.com/iowacomputergurus/netcore.utilities.unittesting)
