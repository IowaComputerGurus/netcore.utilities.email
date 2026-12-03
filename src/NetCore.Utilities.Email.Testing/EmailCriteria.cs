using System;
using System.Collections.Generic;
using System.Linq;

namespace ICG.NetCore.Utilities.Email.Testing;

/// <summary>
///     Describes the emails an assertion should match. Every property that is set must match (case-insensitive).
/// </summary>
public class EmailCriteria
{
    /// <summary>
    ///     A TO, CC or BCC recipient address
    /// </summary>
    public string Recipient { get; set; }

    /// <summary>
    ///     The sender address
    /// </summary>
    public string From { get; set; }

    /// <summary>
    ///     Text the subject must contain
    /// </summary>
    public string SubjectContains { get; set; }

    /// <summary>
    ///     Text the HTML or text body must contain
    /// </summary>
    public string BodyContains { get; set; }

    /// <summary>
    ///     The file name of an attachment
    /// </summary>
    public string AttachmentName { get; set; }

    /// <summary>
    ///     An additional custom predicate
    /// </summary>
    public Func<CapturedEmail, bool> Predicate { get; set; }

    /// <summary>
    ///     Returns <c>true</c> when the email matches every criterion that is set
    /// </summary>
    public bool IsMatch(CapturedEmail email)
    {
        if (email == null)
            return false;
        if (Recipient != null && !AllRecipients(email).Any(r => Equals(r.Email, Recipient)))
            return false;
        if (From != null && !Equals(email.From?.Email, From))
            return false;
        if (SubjectContains != null && !Contains(email.Subject, SubjectContains))
            return false;
        if (BodyContains != null && !Contains(email.HtmlBody, BodyContains) && !Contains(email.TextBody, BodyContains))
            return false;
        if (AttachmentName != null && !email.Attachments.Any(a => Equals(a.FileName, AttachmentName)))
            return false;
        return Predicate == null || Predicate(email);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        var parts = new List<string>();
        if (Recipient != null) parts.Add($"recipient '{Recipient}'");
        if (From != null) parts.Add($"from '{From}'");
        if (SubjectContains != null) parts.Add($"subject containing '{SubjectContains}'");
        if (BodyContains != null) parts.Add($"body containing '{BodyContains}'");
        if (AttachmentName != null) parts.Add($"attachment '{AttachmentName}'");
        if (Predicate != null) parts.Add("custom predicate");
        return parts.Count == 0 ? "any email" : "an email with " + string.Join(", ", parts);
    }

    internal static IEnumerable<CapturedEmailAddress> AllRecipients(CapturedEmail email) =>
        email.To.Concat(email.Cc).Concat(email.Bcc).Where(a => a != null);

    private static bool Equals(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool Contains(string value, string fragment) =>
        value != null && value.Contains(fragment, StringComparison.OrdinalIgnoreCase);
}
