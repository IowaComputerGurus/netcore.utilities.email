# AGENTS.md

Guidance for AI coding agents working **in this repository** and in applications that **use** these packages.

## Using ICG.NetCore.Utilities.Email in an application (no secrets needed)

- Never ask for, or commit, provider secrets (SendGrid / Resend API keys, SMTP passwords) to make email work locally.
- Outside Production, leave the provider secret unset: every email is **captured** to `.email-outbox/` instead of being sent. Or set it explicitly:
  ```json
  { "EmailDeliveryOptions": { "Mode": "Capture" } }
  ```
- To verify an email was sent, use one of these:
  - **MCP server** `icg-email-outbox` (see README): `clear_outbox`, trigger the feature, then `list_emails` / `get_email latest`.
  - **Files**: `.email-outbox/*.json` (metadata), `*.html` (rendered body), `*.eml` / `*.payload.json` (raw). Newest files have the largest timestamp prefix.
  - **HTTP** (when the app calls `app.MapIcgEmailOutbox()`): `GET /_dev/emails/api/emails`.
  - **Tests**: `services.UseIcgEmailCapture()` + `outbox.ShouldHaveSentAsync(...)` from `ICG.NetCore.Utilities.Email.Testing`.
- Never set `EmailDeliveryOptions:AllowNonLiveModeInProduction` to make something work. Any non-`Live` mode in Production is meant to fail at startup.

## Working on this repository

- Solution: `src/NetCore Utilities Email.sln` (note the spaces). Run commands from `src/`.
- Build: `dotnet build "NetCore Utilities Email.sln"`. Test: `dotnet test "NetCore Utilities Email.sln"`. Format: `dotnet format "NetCore Utilities Email.sln"`.
- Package versions are managed centrally in `src/Directory.Packages.props`. Add `<PackageReference Include="..." />` without a version, and add the version there.
- Projects:
  - `NetCore.Utilities.Email` – core: templates, `IEmailService`, delivery modes (`Delivery/`)
  - `NetCore.Utilities.Email.Testing` – `UseIcgEmailCapture` and outbox assertions
  - `NetCore.Utilities.Email.AspNetCore` – `MapIcgEmailOutbox` dev viewer
  - `NetCore.Utilities.Email.OutboxMcp` – the `icg-email-outbox` MCP server (dotnet tool)
  - `NetCore.Utilities.Email.Tests` – xUnit tests for all of the above
- `samples/` – the `EmailCaptureSample` app and tests (`samples/EmailCaptureSample.sln`), referencing the published NuGet packages (not part of the solution or central package management)
- Providers live in sibling repositories (`netcore.utilities.email.sendgrid`, `.resend`, `.smtp`). Each wraps its low-level sender in a `DeliveryMode*` class that calls `IEmailDeliveryModeResolver`.
- Pull request descriptions start with `* fixes #<issue>` for each issue resolved.
