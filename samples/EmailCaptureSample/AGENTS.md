# AGENTS.md (EmailCaptureSample)

Instructions for AI coding agents working in this sample app.

## Ground rules

- Never ask for, or add, a Resend API key. Email is **captured**, not sent, in Development.
- Don't change `EmailDeliveryOptions` to make something work, and never set `AllowNonLiveModeInProduction`.

## Run, trigger, verify

1. Start the app in the background: `dotnet run -- --environment Development` (it listens on http://localhost:5080).
2. Use the `icg-email-outbox` MCP server: call `clear_outbox` before triggering, so old messages don't confuse you.
3. Trigger the feature, for example:
   `curl -X POST http://localhost:5080/signup -H "Content-Type: application/json" -d '{"name":"Ada","email":"ada@example.com"}'`
   `EmailCaptureSample.http` has more requests.
4. Verify with the MCP server: `list_emails`, then `get_email latest`. Check the recipients, subject (Development adds an ` (Development)` suffix), body, and that the template wrapped the content. Use `get_email_html` to review the rendered HTML.
5. If the MCP server isn't available, read `.email-outbox/*.json` / `*.html` directly, or call `GET http://localhost:5080/_dev/emails/api/emails`.
6. Stop the app when you're done.

## When you add or change an email

- Send it through the injected `IEmailService` (`SendMessageAsync` and friends). The default template in `Templates/Default.html` is applied automatically (`[SUBJECT]`, `[PREVIEW]`, `[CONTENT]` tokens).
- HTML-encode user input that goes into a body.
- Add or extend a test in `../EmailCaptureSample.Tests` using `ShouldHaveSentAsync` / `ShouldNotHaveSentAsync`, and run `dotnet test ../EmailCaptureSample.sln`.
- Finish by running the app and checking the real captured email with the MCP server, as above. Report what you verified.
