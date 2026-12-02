namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     Controls what happens when an <see cref="IEmailService" /> implementation is asked to send a message.
/// </summary>
public enum EmailDeliveryMode
{
    /// <summary>
    ///     Messages are delivered through the configured provider (default behavior).
    /// </summary>
    Live = 0,

    /// <summary>
    ///     Messages are NOT delivered; they are captured to the configured <see cref="IEmailOutbox" />. No provider
    ///     secrets are required.
    /// </summary>
    Capture = 1,

    /// <summary>
    ///     Messages are captured to the <see cref="IEmailOutbox" /> and then delivered through the provider.
    /// </summary>
    CaptureAndLive = 2,

    /// <summary>
    ///     Messages are delivered through the provider, but all recipients are replaced with
    ///     <see cref="EmailDeliveryOptions.RedirectTo" />. The original recipients are noted in the subject.
    /// </summary>
    Redirect = 3
}

/// <summary>
///     The storage used for captured email messages
/// </summary>
public enum EmailOutboxType
{
    /// <summary>
    ///     Messages are written to disk (<see cref="EmailDeliveryOptions.OutboxPath" />) as JSON, HTML and raw payload
    ///     files, readable by humans, tools and AI agents.
    /// </summary>
    FileSystem = 0,

    /// <summary>
    ///     Messages are held in memory for the lifetime of the application; ideal for automated tests.
    /// </summary>
    InMemory = 1
}
