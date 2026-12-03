using System;
using System.Linq;
using System.Threading;
using ICG.NetCore.Utilities.Email;
using ICG.NetCore.Utilities.Email.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// ReSharper disable once CheckNamespace
namespace Microsoft.AspNetCore.Builder;

/// <summary>
///     Maps a development-only viewer for emails captured by ICG.NetCore.Utilities.Email
/// </summary>
public static class EmailOutboxEndpointRouteBuilderExtensions
{
    /// <summary>
    ///     The default route prefix
    /// </summary>
    public const string DefaultPattern = "/_dev/emails";

    private const string CapturedHtmlPolicy =
        "sandbox; default-src 'none'; script-src 'none'; object-src 'none'; base-uri 'none'; form-action 'none'; " +
        "frame-ancestors 'self'; img-src https: data:; style-src 'unsafe-inline' https:; font-src https: data:";

    /// <summary>
    ///     Maps the captured email viewer. Does nothing outside Development unless
    ///     <see cref="EmailOutboxViewerOptions.AllowOutsideDevelopment" /> is set.
    /// </summary>
    /// <remarks>
    ///     <list type="table">
    ///         <item><term>GET {pattern}</term><description>HTML list of captured emails</description></item>
    ///         <item><term>GET {pattern}/{id}</term><description>HTML detail page with a sandboxed preview</description></item>
    ///         <item><term>GET {pattern}/{id}/html</term><description>The captured HTML body (sandboxed)</description></item>
    ///         <item><term>GET {pattern}/api/emails?take=50</term><description>JSON list</description></item>
    ///         <item><term>GET {pattern}/api/emails/{id}</term><description>JSON detail</description></item>
    ///         <item><term>GET {pattern}/api/emails/{id}/raw</term><description>Provider-native payload (.eml / JSON)</description></item>
    ///         <item><term>DELETE {pattern}/api/emails</term><description>Clear the outbox</description></item>
    ///     </list>
    /// </remarks>
    /// <param name="endpoints">The endpoint route builder (e.g. the <c>WebApplication</c>)</param>
    /// <param name="pattern">The route prefix, defaults to <see cref="DefaultPattern" /></param>
    /// <param name="configure">Optional viewer configuration</param>
    /// <returns>The route group, or <c>null</c> when the viewer was not mapped</returns>
    public static RouteGroupBuilder MapIcgEmailOutbox(this IEndpointRouteBuilder endpoints,
        string pattern = DefaultPattern, Action<EmailOutboxViewerOptions> configure = null)
    {
        var options = new EmailOutboxViewerOptions();
        configure?.Invoke(options);

        var services = endpoints.ServiceProvider;
        var environment = services.GetService<IHostEnvironment>();
        var logger = services.GetService<ILoggerFactory>()?.CreateLogger("ICG.NetCore.Utilities.Email.AspNetCore");
        if (environment?.IsDevelopment() != true && !options.AllowOutsideDevelopment)
        {
            logger?.LogInformation("Captured email viewer not mapped: environment is {Environment}",
                environment?.EnvironmentName);
            return null;
        }

        var basePath = "/" + pattern.Trim('/');
        var group = endpoints.MapGroup(basePath).ExcludeFromDescription();

        group.MapGet("/", async (IEmailOutbox outbox, IOptions<EmailDeliveryOptions> delivery, CancellationToken ct) =>
            Results.Content(EmailOutboxPages.Index(basePath, await outbox.ListAsync(200, ct), delivery.Value),
                "text/html; charset=utf-8"));

        group.MapGet("/api/emails", async (IEmailOutbox outbox, int? take, CancellationToken ct) =>
            Results.Json(await outbox.ListAsync(Math.Clamp(take ?? 50, 1, 1000), ct),
                FileSystemEmailOutbox.JsonOptions));

        group.MapGet("/api/emails/{id}", async (IEmailOutbox outbox, string id, CancellationToken ct) =>
            await outbox.GetAsync(id, ct) is { } email
                ? Results.Json(email, FileSystemEmailOutbox.JsonOptions)
                : Results.NotFound());

        group.MapGet("/api/emails/{id}/raw", async (IEmailOutbox outbox, string id, HttpContext http, CancellationToken ct) =>
        {
            var email = await outbox.GetAsync(id, ct);
            if (email?.RawContent == null)
                return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Text(email.RawContent,
                email.RawContentType == "application/json" ? "application/json" : "text/plain; charset=utf-8");
        });

        group.MapGet("/{id}", async (IEmailOutbox outbox, string id, CancellationToken ct) =>
            await outbox.GetAsync(id, ct) is { } email
                ? Results.Content(EmailOutboxPages.Detail(basePath, email), "text/html; charset=utf-8")
                : Results.NotFound());

        group.MapGet("/{id}/html", async (IEmailOutbox outbox, string id, HttpContext http, CancellationToken ct) =>
        {
            var email = await outbox.GetAsync(id, ct);
            if (email == null)
                return Results.NotFound();
            //Captured HTML is untrusted: render it sandboxed so scripts cannot run on this origin
            http.Response.Headers.ContentSecurityPolicy = CapturedHtmlPolicy;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Content(email.HtmlBody ?? string.Empty, "text/html; charset=utf-8");
        });

        if (options.AllowClear)
            group.MapDelete("/api/emails", async (IEmailOutbox outbox, CancellationToken ct) =>
            {
                await outbox.ClearAsync(ct);
                return Results.NoContent();
            });

        logger?.LogWarning("Captured email viewer mapped at {Path}", basePath);
        return group;
    }
}
