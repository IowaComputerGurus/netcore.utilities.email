using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     Validates <see cref="EmailDeliveryOptions" />; registered with <c>ValidateOnStart</c> so that unsafe configuration
///     stops the application from starting.
/// </summary>
public class EmailDeliveryOptionsValidator : IValidateOptions<EmailDeliveryOptions>
{
    private readonly IHostEnvironment _hostEnvironment;

    /// <summary>
    ///     DI constructor
    /// </summary>
    /// <param name="hostEnvironment">
    ///     The host environment. When unavailable the application is treated as Production (fail safe).
    /// </param>
    public EmailDeliveryOptionsValidator(IHostEnvironment hostEnvironment = null)
    {
        _hostEnvironment = hostEnvironment;
    }

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string name, EmailDeliveryOptions options)
    {
        var error = GetValidationError(options, _hostEnvironment?.IsProduction() ?? true);
        return error == null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(error);
    }

    /// <summary>
    ///     Returns a description of what is wrong with the options, or <c>null</c> when they are valid
    /// </summary>
    public static string GetValidationError(EmailDeliveryOptions options, bool isProduction)
    {
        if (options == null)
            return null;

        if (isProduction && options.Mode != EmailDeliveryMode.Live && !options.AllowNonLiveModeInProduction)
            return
                $"EmailDeliveryOptions:Mode is '{options.Mode}' but the application is running in Production. " +
                "Emails would not be delivered as expected. Set EmailDeliveryOptions:Mode to 'Live' for Production, " +
                "or explicitly set EmailDeliveryOptions:AllowNonLiveModeInProduction to true if this is intentional.";

        if (options.Mode == EmailDeliveryMode.Redirect && string.IsNullOrWhiteSpace(options.RedirectTo))
            return "EmailDeliveryOptions:Mode is 'Redirect' but EmailDeliveryOptions:RedirectTo is not set.";

        if (options.OutboxType == EmailOutboxType.FileSystem && string.IsNullOrWhiteSpace(options.OutboxPath))
            return "EmailDeliveryOptions:OutboxPath is required when using the FileSystem outbox.";

        return null;
    }
}
