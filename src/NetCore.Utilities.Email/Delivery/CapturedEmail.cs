using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     A provider-neutral representation of an email message that was captured rather than (or in addition to) being
///     delivered.
/// </summary>
public class CapturedEmail
{
    /// <summary>
    ///     Unique identifier of the captured message
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    ///     When the message was captured (UTC)
    /// </summary>
    public DateTimeOffset CapturedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    ///     The provider that built the message (e.g. SendGrid, Resend, Smtp)
    /// </summary>
    public string Provider { get; set; }

    /// <summary>
    ///     The effective delivery mode used when the message was captured
    /// </summary>
    public EmailDeliveryMode DeliveryMode { get; set; }

    /// <summary>
    ///     Indicates the message was also handed to the live provider
    /// </summary>
    public bool SentLive { get; set; }

    /// <summary>
    ///     The hosting environment name at the time of capture
    /// </summary>
    public string EnvironmentName { get; set; }

    /// <summary>
    ///     The sender
    /// </summary>
    public CapturedEmailAddress From { get; set; }

    /// <summary>
    ///     The reply-to address, if any
    /// </summary>
    public CapturedEmailAddress ReplyTo { get; set; }

    /// <summary>
    ///     Primary recipients
    /// </summary>
    public List<CapturedEmailAddress> To { get; set; } = new();

    /// <summary>
    ///     CC recipients
    /// </summary>
    public List<CapturedEmailAddress> Cc { get; set; } = new();

    /// <summary>
    ///     BCC recipients
    /// </summary>
    public List<CapturedEmailAddress> Bcc { get; set; } = new();

    /// <summary>
    ///     The final subject, after token replacement and any environment suffix
    /// </summary>
    public string Subject { get; set; }

    /// <summary>
    ///     The final HTML body, after templating and token replacement
    /// </summary>
    public string HtmlBody { get; set; }

    /// <summary>
    ///     The plain text body, if provided
    /// </summary>
    public string TextBody { get; set; }

    /// <summary>
    ///     Attachment metadata (content is available in <see cref="RawContent" /> where the provider supports it)
    /// </summary>
    public List<CapturedEmailAttachment> Attachments { get; set; } = new();

    /// <summary>
    ///     The provider-native message (e.g. SendGrid JSON payload or SMTP .eml). Stored alongside, not inside, the JSON
    ///     metadata by the file system outbox.
    /// </summary>
    [JsonIgnore]
    public string RawContent { get; set; }

    /// <summary>
    ///     The media type of <see cref="RawContent" />, e.g. <c>application/json</c> or <c>message/rfc822</c>
    /// </summary>
    public string RawContentType { get; set; }
}

/// <summary>
///     An email address with an optional display name
/// </summary>
public class CapturedEmailAddress
{
    /// <summary>
    ///     Parameterless constructor for serialization
    /// </summary>
    public CapturedEmailAddress()
    {
    }

    /// <summary>
    ///     Creates a new address
    /// </summary>
    public CapturedEmailAddress(string email, string name = null)
    {
        Email = email;
        Name = name;
    }

    /// <summary>
    ///     The email address
    /// </summary>
    public string Email { get; set; }

    /// <summary>
    ///     The display name
    /// </summary>
    public string Name { get; set; }

    /// <inheritdoc />
    public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Email : $"{Name} <{Email}>";
}

/// <summary>
///     Metadata about a captured attachment
/// </summary>
public class CapturedEmailAttachment
{
    /// <summary>
    ///     The attachment file name
    /// </summary>
    public string FileName { get; set; }

    /// <summary>
    ///     The attachment content type
    /// </summary>
    public string ContentType { get; set; }

    /// <summary>
    ///     Size of the attachment content in bytes
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    ///     Lower-case hex SHA-256 hash of the attachment content
    /// </summary>
    public string Sha256 { get; set; }

    /// <summary>
    ///     Creates attachment metadata from raw content
    /// </summary>
    public static CapturedEmailAttachment FromContent(string fileName, string contentType, byte[] content)
    {
        content ??= Array.Empty<byte>();
        return new CapturedEmailAttachment
        {
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = content.LongLength,
            Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)).ToLowerInvariant()
        };
    }
}
