using System;
using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     Determines the effective <see cref="EmailDeliveryMode" /> for a provider, applying production safety rules.
/// </summary>
public interface IEmailDeliveryModeResolver
{
    /// <summary>
    ///     Resolves the delivery mode a provider should use for the next message
    /// </summary>
    /// <param name="providerName">The provider name, used for logging (e.g. SendGrid)</param>
    /// <param name="providerConfigured">
    ///     <c>true</c> when the provider has the configuration it needs to send live (API key, server, etc.)
    /// </param>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a non-live mode is requested in Production without
    ///     <see cref="EmailDeliveryOptions.AllowNonLiveModeInProduction" />, or Redirect is requested without
    ///     <see cref="EmailDeliveryOptions.RedirectTo" />
    /// </exception>
    EmailDeliveryMode Resolve(string providerName, bool providerConfigured);
}

/// <inheritdoc />
public class EmailDeliveryModeResolver : IEmailDeliveryModeResolver
{
    private readonly IOptions<EmailDeliveryOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<EmailDeliveryModeResolver> _logger;
    private readonly ConcurrentDictionary<string, EmailDeliveryMode> _logged = new();

    /// <summary>
    ///     DI constructor
    /// </summary>
    /// <param name="options">Delivery options</param>
    /// <param name="hostEnvironment">
    ///     The host environment. When unavailable the application is treated as Production (fail safe).
    /// </param>
    /// <param name="logger">Logger</param>
    public EmailDeliveryModeResolver(IOptions<EmailDeliveryOptions> options, IHostEnvironment hostEnvironment = null,
        ILogger<EmailDeliveryModeResolver> logger = null)
    {
        _options = options;
        _hostEnvironment = hostEnvironment;
        _logger = logger ?? NullLogger<EmailDeliveryModeResolver>.Instance;
    }

    /// <inheritdoc />
    public EmailDeliveryMode Resolve(string providerName, bool providerConfigured)
    {
        var options = _options.Value ?? new EmailDeliveryOptions();
        var isProduction = _hostEnvironment?.IsProduction() ?? true;

        var error = EmailDeliveryOptionsValidator.GetValidationError(options, isProduction);
        if (error != null)
            throw new InvalidOperationException(error);

        var mode = options.Mode;
        if (mode == EmailDeliveryMode.Live && !providerConfigured && options.AutoCaptureWhenUnconfigured &&
            !isProduction)
            mode = EmailDeliveryMode.Capture;

        LogOnce(providerName, options, mode, providerConfigured);
        return mode;
    }

    private void LogOnce(string providerName, EmailDeliveryOptions options, EmailDeliveryMode mode,
        bool providerConfigured)
    {
        var key = providerName ?? string.Empty;
        if (_logged.TryGetValue(key, out var previous) && previous == mode)
            return;
        _logged[key] = mode;

        if (mode == EmailDeliveryMode.Live)
            return;

        var target = options.OutboxType == EmailOutboxType.FileSystem ? options.OutboxPath : "in-memory outbox";
        if (mode != options.Mode)
            _logger.LogWarning(
                "{Provider} is not configured (configured: {Configured}); email delivery AUTOMATICALLY switched to {Mode} in environment {Environment}. Messages will be written to {Outbox} and NOT delivered.",
                providerName, providerConfigured, mode, _hostEnvironment?.EnvironmentName, target);
        else
            _logger.LogWarning(
                "{Provider} email delivery mode is {Mode} in environment {Environment} (outbox: {Outbox}, redirect: {RedirectTo}).",
                providerName, mode, _hostEnvironment?.EnvironmentName, target, options.RedirectTo);
    }
}
