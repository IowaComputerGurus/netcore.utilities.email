using System.Collections.Generic;
using System.Linq;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     Helpers used by providers to implement <see cref="EmailDeliveryMode.Redirect" /> consistently
/// </summary>
public static class EmailRedirectHelper
{
    /// <summary>
    ///     Builds the subject used for a redirected message, preserving the original recipients for traceability
    /// </summary>
    /// <param name="subject">The original subject</param>
    /// <param name="to">Original TO recipients</param>
    /// <param name="cc">Original CC recipients</param>
    /// <param name="bcc">Original BCC recipients</param>
    public static string BuildRedirectedSubject(string subject, IEnumerable<string> to, IEnumerable<string> cc = null,
        IEnumerable<string> bcc = null)
    {
        var parts = new List<string> { $"To: {Join(to)}" };
        var ccList = Join(cc);
        if (ccList.Length > 0)
            parts.Add($"Cc: {ccList}");
        var bccList = Join(bcc);
        if (bccList.Length > 0)
            parts.Add($"Bcc: {bccList}");
        return $"[Redirected | {string.Join(" | ", parts)}] {subject}";
    }

    private static string Join(IEnumerable<string> values) =>
        values == null ? string.Empty : string.Join(", ", values.Where(v => !string.IsNullOrWhiteSpace(v)));
}
