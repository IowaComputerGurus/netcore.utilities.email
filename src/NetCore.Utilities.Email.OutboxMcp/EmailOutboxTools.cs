using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;

namespace ICG.NetCore.Utilities.Email.OutboxMcp;

/// <summary>
///     MCP tools for inspecting emails captured by ICG.NetCore.Utilities.Email
/// </summary>
[McpServerToolType]
public class EmailOutboxTools
{
    private readonly OutboxLocator _locator;

    /// <summary>
    ///     DI constructor
    /// </summary>
    public EmailOutboxTools(OutboxLocator locator)
    {
        _locator = locator;
    }

    /// <summary>
    ///     Describes where the server is looking for captured emails
    /// </summary>
    [McpServerTool(Name = "get_outbox_info", ReadOnly = true, Idempotent = true)]
    [Description("Shows which email outbox folders are being read and how many captured emails each holds. Call this first if no emails are found: the application must run with EmailDeliveryOptions:Mode=Capture (or with no provider secret outside Production) to capture emails.")]
    public async Task<string> GetOutboxInfo(CancellationToken cancellationToken = default)
    {
        var folders = new List<object>();
        foreach (var directory in _locator.GetDirectories())
        {
            var emails = await new FileSystemEmailOutbox(directory, 0).ListAsync(cancellationToken: cancellationToken);
            folders.Add(new { path = directory, emailCount = emails.Count, newest = emails.FirstOrDefault()?.CapturedAtUtc });
        }

        return Serialize(new
        {
            mode = _locator.IsExplicit ? "explicit" : "discovered",
            searchRoot = _locator.IsExplicit ? null : _locator.SearchRoot,
            folders,
            hint = folders.Count == 0
                ? "No .email-outbox folder found. Run the application with EmailDeliveryOptions:Mode=Capture, or start this server with --outbox <path>."
                : null
        });
    }

    /// <summary>
    ///     Lists captured emails, newest first
    /// </summary>
    [McpServerTool(Name = "list_emails", ReadOnly = true, Idempotent = true)]
    [Description("Lists captured emails newest first, with id, time, provider, from, recipients, subject and attachment names. Bodies are not included; use get_email for those.")]
    public async Task<string> ListEmails(
        [Description("Maximum number of emails to return (default 20, max 200)")] int take = 20,
        [Description("Only emails sent to this address (To, Cc or Bcc)")] string recipient = null,
        [Description("Only emails whose subject contains this text (case-insensitive)")] string subjectContains = null,
        CancellationToken cancellationToken = default)
    {
        var emails = (await LoadAllAsync(cancellationToken))
            .Where(e => recipient == null || Recipients(e).Any(r => string.Equals(r.Email, recipient, StringComparison.OrdinalIgnoreCase)))
            .Where(e => subjectContains == null || (e.Subject?.Contains(subjectContains, StringComparison.OrdinalIgnoreCase) ?? false))
            .Take(Math.Clamp(take, 1, 200))
            .Select(Summary);
        return Serialize(emails);
    }

    /// <summary>
    ///     Gets one captured email, including bodies
    /// </summary>
    [McpServerTool(Name = "get_email", ReadOnly = true, Idempotent = true)]
    [Description("Gets one captured email by id with all metadata, the rendered HTML body and the text body. Use 'latest' as the id for the most recent email.")]
    public async Task<string> GetEmail(
        [Description("The email id from list_emails, or 'latest'")] string id,
        CancellationToken cancellationToken = default)
    {
        var email = await FindAsync(id, cancellationToken);
        return email == null ? NotFound(id) : Serialize(email);
    }

    /// <summary>
    ///     Gets the rendered HTML body of one captured email
    /// </summary>
    [McpServerTool(Name = "get_email_html", ReadOnly = true, Idempotent = true)]
    [Description("Returns only the rendered HTML body of a captured email (after templates and token replacement). Use 'latest' for the most recent email.")]
    public async Task<string> GetEmailHtml(
        [Description("The email id from list_emails, or 'latest'")] string id,
        CancellationToken cancellationToken = default)
    {
        var email = await FindAsync(id, cancellationToken);
        return email == null ? NotFound(id) : email.HtmlBody ?? string.Empty;
    }

    /// <summary>
    ///     Gets the provider-native payload of one captured email
    /// </summary>
    [McpServerTool(Name = "get_email_raw", ReadOnly = true, Idempotent = true)]
    [Description("Returns the provider-native payload of a captured email: the full .eml for SMTP, or the JSON request body for SendGrid / Resend. Useful for checking headers and attachment content.")]
    public async Task<string> GetEmailRaw(
        [Description("The email id from list_emails, or 'latest'")] string id,
        CancellationToken cancellationToken = default)
    {
        var email = await FindAsync(id, cancellationToken);
        if (email == null)
            return NotFound(id);
        return email.RawContent ?? $"Email '{id}' has no raw payload.";
    }

    /// <summary>
    ///     Searches captured emails
    /// </summary>
    [McpServerTool(Name = "search_emails", ReadOnly = true, Idempotent = true)]
    [Description("Searches captured emails for text in the subject, HTML or text body, sender, recipients or attachment names (case-insensitive). Returns summaries, newest first.")]
    public async Task<string> SearchEmails(
        [Description("The text to search for")] string query,
        [Description("Maximum number of results (default 20, max 200)")] int take = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return "Provide a non-empty query.";
        var emails = (await LoadAllAsync(cancellationToken))
            .Where(e => Matches(e, query))
            .Take(Math.Clamp(take, 1, 200))
            .Select(Summary);
        return Serialize(emails);
    }

    /// <summary>
    ///     Deletes all captured emails
    /// </summary>
    [McpServerTool(Name = "clear_outbox", Destructive = true, Idempotent = true)]
    [Description("Deletes every captured email from all outbox folders being read. Useful before triggering an action so only its emails remain. Cannot be undone.")]
    public async Task<string> ClearOutbox(CancellationToken cancellationToken = default)
    {
        var directories = _locator.GetDirectories();
        foreach (var directory in directories)
            await new FileSystemEmailOutbox(directory, 0).ClearAsync(cancellationToken);
        return $"Cleared {directories.Count} outbox folder(s).";
    }

    private async Task<List<CapturedEmail>> LoadAllAsync(CancellationToken cancellationToken)
    {
        var all = new List<CapturedEmail>();
        foreach (var directory in _locator.GetDirectories())
            all.AddRange(await new FileSystemEmailOutbox(directory, 0).ListAsync(cancellationToken: cancellationToken));
        return all.OrderByDescending(e => e.CapturedAtUtc).ToList();
    }

    private async Task<CapturedEmail> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (string.Equals(id, "latest", StringComparison.OrdinalIgnoreCase))
        {
            var latest = (await LoadAllAsync(cancellationToken)).FirstOrDefault();
            id = latest?.Id;
        }

        if (!FileSystemEmailOutbox.IsSafeId(id))
            return null;
        foreach (var directory in _locator.GetDirectories())
        {
            var email = await new FileSystemEmailOutbox(directory, 0).GetAsync(id, cancellationToken);
            if (email != null)
                return email;
        }

        return null;
    }

    private static bool Matches(CapturedEmail email, string query)
    {
        bool Has(string value) => value?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false;
        return Has(email.Subject) || Has(email.HtmlBody) || Has(email.TextBody) || Has(email.From?.Email) ||
               Recipients(email).Any(r => Has(r.Email) || Has(r.Name)) || email.Attachments.Any(a => Has(a.FileName));
    }

    private static IEnumerable<CapturedEmailAddress> Recipients(CapturedEmail email) =>
        email.To.Concat(email.Cc).Concat(email.Bcc).Where(r => r != null);

    private static object Summary(CapturedEmail email) => new
    {
        id = email.Id,
        capturedAtUtc = email.CapturedAtUtc,
        provider = email.Provider,
        deliveryMode = email.DeliveryMode.ToString(),
        from = email.From?.ToString(),
        to = email.To.Select(t => t.ToString()),
        cc = email.Cc.Select(t => t.ToString()),
        bcc = email.Bcc.Select(t => t.ToString()),
        subject = email.Subject,
        attachments = email.Attachments.Select(a => a.FileName)
    };

    private static string NotFound(string id) =>
        $"No captured email with id '{id}'. Use list_emails to see available ids, or get_outbox_info if the outbox looks empty.";

    private static string Serialize(object value) => JsonSerializer.Serialize(value, FileSystemEmailOutbox.JsonOptions);
}
