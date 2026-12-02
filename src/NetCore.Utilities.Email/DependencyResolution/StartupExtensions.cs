using System.IO;
using System.Linq;
using ICG.NetCore.Utilities.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

// ReSharper disable once CheckNamespace
namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    ///     Dependency injection registration for ICG.NetCore.Utilities.Email
    /// </summary>
    public static class StartupExtensions
    {
        /// <summary>
        ///     Registers the items included in the ICG AspNetCore Utilities project for Dependency Injection
        /// </summary>
        /// <param name="services">Your existing services collection</param>
        /// <param name="configuration">The configuration instance to load settings</param>
        public static void UseIcgNetCoreUtilitiesEmail(this IServiceCollection services,
            IConfiguration configuration)
        {
            services.Configure<EmailTemplateSettings>(configuration.GetSection(nameof(EmailTemplateSettings)));
            services.AddTransient<IEmailTemplateFactory, EmailTemplateFactory>();
            services.AddIcgEmailDelivery(configuration);
        }

        /// <summary>
        ///     Registers the provider-neutral delivery mode infrastructure (<see cref="EmailDeliveryOptions" />,
        ///     <see cref="IEmailDeliveryModeResolver" /> and <see cref="IEmailOutbox" />). Called automatically by
        ///     <see cref="UseIcgNetCoreUtilitiesEmail" />; safe to call more than once.
        /// </summary>
        /// <param name="services">Your existing services collection</param>
        /// <param name="configuration">The configuration instance to load settings</param>
        public static IServiceCollection AddIcgEmailDelivery(this IServiceCollection services,
            IConfiguration configuration)
        {
            if (services.Any(d => d.ServiceType == typeof(EmailDeliveryMarker)))
                return services;
            services.AddSingleton<EmailDeliveryMarker>();

            services.AddOptions<EmailDeliveryOptions>()
                .Bind(configuration.GetSection(EmailDeliveryOptions.SectionName))
                .ValidateOnStart();
            services.AddSingleton<IValidateOptions<EmailDeliveryOptions>>(sp =>
                new EmailDeliveryOptionsValidator(sp.GetService<IHostEnvironment>()));

            services.TryAddSingleton<IEmailDeliveryModeResolver>(sp => new EmailDeliveryModeResolver(
                sp.GetRequiredService<IOptions<EmailDeliveryOptions>>(),
                sp.GetService<IHostEnvironment>(),
                sp.GetService<Logging.ILogger<EmailDeliveryModeResolver>>()));

            services.TryAddSingleton<IEmailOutbox>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<EmailDeliveryOptions>>().Value;
                if (options.OutboxType == EmailOutboxType.InMemory)
                    return new InMemoryEmailOutbox(sp.GetRequiredService<IOptions<EmailDeliveryOptions>>());

                var path = options.OutboxPath;
                if (!Path.IsPathRooted(path))
                {
                    var root = sp.GetService<IHostEnvironment>()?.ContentRootPath;
                    path = Path.Combine(string.IsNullOrEmpty(root) ? Directory.GetCurrentDirectory() : root, path);
                }

                return new FileSystemEmailOutbox(path, options.MaxOutboxMessages);
            });

            return services;
        }

        private sealed class EmailDeliveryMarker
        {
        }
    }
}
