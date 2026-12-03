using ICG.NetCore.Utilities.Email;
using ICG.NetCore.Utilities.Email.Testing;
using Microsoft.Extensions.DependencyInjection.Extensions;

// ReSharper disable once CheckNamespace
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
///     Dependency injection helpers for testing applications that use ICG.NetCore.Utilities.Email
/// </summary>
public static class EmailTestingServiceCollectionExtensions
{
    /// <summary>
    ///     Forces <see cref="EmailDeliveryMode.Capture" /> with a single <see cref="InMemoryEmailOutbox" />, so no email is
    ///     ever delivered and no provider secrets are needed. Works whether it is called before or after the provider
    ///     registration (e.g. inside <c>WebApplicationFactory.ConfigureTestServices</c>).
    /// </summary>
    /// <param name="services">The service collection</param>
    /// <returns>The service collection, for chaining</returns>
    /// <remarks>
    ///     Test hosts may run with any environment name, so this also sets
    ///     <see cref="EmailDeliveryOptions.AllowNonLiveModeInProduction" />. Only call it from test code.
    /// </remarks>
    public static IServiceCollection UseIcgEmailCapture(this IServiceCollection services)
    {
        services.PostConfigure<EmailDeliveryOptions>(options =>
        {
            options.Mode = EmailDeliveryMode.Capture;
            options.OutboxType = EmailOutboxType.InMemory;
            options.AllowNonLiveModeInProduction = true;
        });

        services.RemoveAll<InMemoryEmailOutbox>();
        services.RemoveAll<IEmailOutbox>();
        services.AddSingleton(new InMemoryEmailOutbox());
        services.AddSingleton<IEmailOutbox>(sp => sp.GetRequiredService<InMemoryEmailOutbox>());
        services.TryAddSingleton<EmailCaptureMarker>();
        return services;
    }
}
