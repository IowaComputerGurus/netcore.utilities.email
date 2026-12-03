namespace ICG.NetCore.Utilities.Email.AspNetCore;

/// <summary>
///     Options for the captured email viewer endpoints
/// </summary>
public class EmailOutboxViewerOptions
{
    /// <summary>
    ///     When <c>false</c> (default) the endpoints are only mapped in the Development environment. Captured emails can
    ///     contain personal data and the endpoints have no authentication, so only enable this for trusted, non-public
    ///     environments.
    /// </summary>
    public bool AllowOutsideDevelopment { get; set; }

    /// <summary>
    ///     Allows the <c>DELETE</c> endpoint that clears the outbox. Defaults to <c>true</c>.
    /// </summary>
    public bool AllowClear { get; set; } = true;
}
