using System.ComponentModel.DataAnnotations;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     Provider-neutral delivery configuration, shared by all ICG.NetCore.Utilities.Email provider implementations.
///     Loaded from the <c>EmailDeliveryOptions</c> configuration section.
/// </summary>
public class EmailDeliveryOptions
{
    /// <summary>
    ///     The configuration section name used to bind these options
    /// </summary>
    public const string SectionName = nameof(EmailDeliveryOptions);

    /// <summary>
    ///     The requested delivery mode. Defaults to <see cref="EmailDeliveryMode.Live" />.
    /// </summary>
    [Display(Name = "Delivery Mode")]
    public EmailDeliveryMode Mode { get; set; } = EmailDeliveryMode.Live;

    /// <summary>
    ///     When <c>true</c> (default) and the application is NOT running in Production, a provider that is missing its
    ///     required configuration (API key, server, etc.) will capture messages instead of failing. This never applies in
    ///     Production.
    /// </summary>
    [Display(Name = "Auto Capture When Unconfigured")]
    public bool AutoCaptureWhenUnconfigured { get; set; } = true;

    /// <summary>
    ///     Where captured messages are stored. Defaults to <see cref="EmailOutboxType.FileSystem" />.
    /// </summary>
    [Display(Name = "Outbox Type")]
    public EmailOutboxType OutboxType { get; set; } = EmailOutboxType.FileSystem;

    /// <summary>
    ///     The folder used by the file system outbox. Relative paths are resolved from the application content root.
    ///     Defaults to <c>.email-outbox</c>.
    /// </summary>
    [Display(Name = "Outbox Path")]
    public string OutboxPath { get; set; } = ".email-outbox";

    /// <summary>
    ///     The maximum number of messages retained by the outbox; the oldest are removed first. Defaults to 500. Set to 0
    ///     for no limit.
    /// </summary>
    [Display(Name = "Max Outbox Messages")]
    public int MaxOutboxMessages { get; set; } = 500;

    /// <summary>
    ///     The address that receives all messages when using <see cref="EmailDeliveryMode.Redirect" />.
    /// </summary>
    [Display(Name = "Redirect To")]
    public string RedirectTo { get; set; }

    /// <summary>
    ///     Safety switch. Unless set to <c>true</c>, any mode other than <see cref="EmailDeliveryMode.Live" /> causes the
    ///     application to fail at startup when running in Production.
    /// </summary>
    [Display(Name = "Allow Non-Live Mode In Production")]
    public bool AllowNonLiveModeInProduction { get; set; }
}
