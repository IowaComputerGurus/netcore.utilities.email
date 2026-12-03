using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ICG.NetCore.Utilities.Email.Testing;

/// <summary>
///     Assertions for an <see cref="IEmailOutbox" />. Failures throw <see cref="EmailAssertionException" /> with a
///     summary of what WAS captured, to make test failures easy to diagnose.
/// </summary>
public static class EmailOutboxAssertions
{
    /// <summary>
    ///     Asserts that at least one captured email matches and returns the newest match
    /// </summary>
    public static async Task<CapturedEmail> ShouldHaveSentAsync(this IEmailOutbox outbox, string recipient = null,
        string subjectContains = null, string bodyContains = null, string from = null, string attachmentName = null)
    {
        return await outbox.ShouldHaveSentAsync(new EmailCriteria
        {
            Recipient = recipient,
            SubjectContains = subjectContains,
            BodyContains = bodyContains,
            From = from,
            AttachmentName = attachmentName
        });
    }

    /// <summary>
    ///     Asserts that at least one captured email matches the criteria and returns the newest match
    /// </summary>
    public static async Task<CapturedEmail> ShouldHaveSentAsync(this IEmailOutbox outbox, EmailCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        var emails = await outbox.ListAsync();
        var match = emails.FirstOrDefault(criteria.IsMatch);
        if (match == null)
            throw new EmailAssertionException($"Expected {criteria} to have been sent, but none matched.{Describe(emails)}");
        return match;
    }

    /// <summary>
    ///     Asserts that no captured email matches the criteria (or that nothing was sent when no criteria are given)
    /// </summary>
    public static async Task ShouldNotHaveSentAsync(this IEmailOutbox outbox, string recipient = null,
        string subjectContains = null, string bodyContains = null, string from = null, string attachmentName = null)
    {
        var criteria = new EmailCriteria
        {
            Recipient = recipient,
            SubjectContains = subjectContains,
            BodyContains = bodyContains,
            From = from,
            AttachmentName = attachmentName
        };
        var emails = await outbox.ListAsync();
        var matches = emails.Where(criteria.IsMatch).ToList();
        if (matches.Count > 0)
            throw new EmailAssertionException($"Expected no {criteria} to have been sent, but {matches.Count} matched.{Describe(matches)}");
    }

    /// <summary>
    ///     Asserts the exact number of captured emails (optionally only those matching the criteria)
    /// </summary>
    public static async Task<IReadOnlyList<CapturedEmail>> ShouldHaveSentCountAsync(this IEmailOutbox outbox,
        int expected, EmailCriteria criteria = null)
    {
        var emails = await outbox.ListAsync();
        var matches = (criteria == null ? emails : emails.Where(criteria.IsMatch)).ToList();
        if (matches.Count != expected)
            throw new EmailAssertionException(
                $"Expected {expected} email(s){(criteria == null ? string.Empty : $" matching {criteria}")} but found {matches.Count}.{Describe(emails)}");
        return matches;
    }

    /// <summary>
    ///     Returns the most recently captured email, failing when nothing was captured
    /// </summary>
    public static async Task<CapturedEmail> LastAsync(this IEmailOutbox outbox)
    {
        var last = (await outbox.ListAsync(1)).FirstOrDefault();
        return last ?? throw new EmailAssertionException("Expected an email to have been sent, but the outbox is empty.");
    }

    private static string Describe(IEnumerable<CapturedEmail> emails)
    {
        var list = emails.ToList();
        if (list.Count == 0)
            return " The outbox is empty.";
        var builder = new StringBuilder($" Captured ({list.Count}):");
        foreach (var email in list.Take(20))
            builder.Append($"{Environment.NewLine}  - '{email.Subject}' to {string.Join(", ", EmailCriteria.AllRecipients(email))} from {email.From}");
        if (list.Count > 20)
            builder.Append($"{Environment.NewLine}  ... and {list.Count - 20} more");
        return builder.ToString();
    }
}
