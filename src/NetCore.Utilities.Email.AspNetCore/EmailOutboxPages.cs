using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using ICG.NetCore.Utilities.Email;

namespace ICG.NetCore.Utilities.Email.AspNetCore;

/// <summary>
///     Minimal, dependency-free HTML pages for the captured email viewer. All captured values are HTML encoded.
/// </summary>
internal static class EmailOutboxPages
{
    private const string Style = """
        <style>
          :root { color-scheme: light dark; font-family: system-ui, sans-serif; }
          body { margin: 0 auto; max-width: 1100px; padding: 16px; }
          table { border-collapse: collapse; width: 100%; }
          th, td { text-align: left; padding: 6px 8px; border-bottom: 1px solid #8884; vertical-align: top; }
          code, .muted { color: #888; font-size: .85em; }
          iframe { width: 100%; height: 70vh; border: 1px solid #8886; background: #fff; }
          dl { display: grid; grid-template-columns: max-content 1fr; gap: 4px 12px; }
          dt { font-weight: 600; }
        </style>
        """;

    public static string Index(string basePath, IReadOnlyList<CapturedEmail> emails, EmailDeliveryOptions delivery)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html><head><meta charset=\"utf-8\"><title>Captured emails</title>").Append(Style)
            .Append("</head><body><h1>Captured emails</h1>")
            .Append($"<p class=\"muted\">Delivery mode: <b>{E(delivery?.Mode.ToString())}</b> &middot; outbox: {E(delivery?.OutboxType.ToString())} &middot; ")
            .Append($"JSON: <a href=\"{E(basePath)}/api/emails\">{E(basePath)}/api/emails</a></p>");
        if (emails.Count == 0)
        {
            html.Append("<p>No emails have been captured yet.</p>");
        }
        else
        {
            html.Append("<table><thead><tr><th>Captured (UTC)</th><th>Subject</th><th>To</th><th>Provider</th><th></th></tr></thead><tbody>");
            foreach (var email in emails)
                html.Append("<tr>")
                    .Append($"<td>{E(email.CapturedAtUtc.ToString("yyyy-MM-dd HH:mm:ss"))}</td>")
                    .Append($"<td><a href=\"{E(basePath)}/{E(email.Id)}\">{E(email.Subject)}</a></td>")
                    .Append($"<td>{E(string.Join(", ", email.To.Select(t => t.ToString())))}</td>")
                    .Append($"<td>{E(email.Provider)}</td>")
                    .Append($"<td>{(email.Attachments.Count > 0 ? $"📎 {email.Attachments.Count}" : string.Empty)}</td>")
                    .Append("</tr>");
            html.Append("</tbody></table>");
        }

        return html.Append("</body></html>").ToString();
    }

    public static string Detail(string basePath, CapturedEmail email)
    {
        var html = new StringBuilder();
        html.Append($"<!doctype html><html><head><meta charset=\"utf-8\"><title>{E(email.Subject)}</title>").Append(Style)
            .Append($"</head><body><p><a href=\"{E(basePath)}\">&larr; All captured emails</a></p>")
            .Append($"<h1>{E(email.Subject)}</h1><dl>")
            .Append(Row("From", email.From?.ToString()))
            .Append(Row("To", string.Join(", ", email.To.Select(t => t.ToString()))))
            .Append(Row("Cc", string.Join(", ", email.Cc.Select(t => t.ToString()))))
            .Append(Row("Bcc", string.Join(", ", email.Bcc.Select(t => t.ToString()))))
            .Append(Row("Reply-To", email.ReplyTo?.ToString()))
            .Append(Row("Captured (UTC)", email.CapturedAtUtc.ToString("u")))
            .Append(Row("Provider", $"{email.Provider} ({email.DeliveryMode}{(email.SentLive ? ", also sent live" : string.Empty)})"))
            .Append(Row("Environment", email.EnvironmentName))
            .Append(Row("Attachments", string.Join(", ", email.Attachments.Select(a => $"{a.FileName} ({a.SizeBytes:N0} bytes)"))))
            .Append("</dl>")
            .Append($"<p class=\"muted\"><a href=\"{E(basePath)}/api/emails/{E(email.Id)}\">JSON</a>")
            .Append(email.RawContent != null ? $" &middot; <a href=\"{E(basePath)}/api/emails/{E(email.Id)}/raw\">Raw payload</a>" : string.Empty)
            .Append($" &middot; <a href=\"{E(basePath)}/{E(email.Id)}/html\" target=\"_blank\" rel=\"noopener\">Open HTML</a></p>")
            .Append($"<iframe sandbox title=\"Email preview\" src=\"{E(basePath)}/{E(email.Id)}/html\"></iframe>");
        if (!string.IsNullOrEmpty(email.TextBody))
            html.Append("<h2>Text body</h2><pre>").Append(E(email.TextBody)).Append("</pre>");
        return html.Append("</body></html>").ToString();
    }

    private static string Row(string label, string value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : $"<dt>{E(label)}</dt><dd>{E(value)}</dd>";

    private static string E(string value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
