using System;
using System.IO;
using ICG.NetCore.Utilities.Email.OutboxMcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// icg-email-outbox: an MCP stdio server for emails captured by ICG.NetCore.Utilities.Email.
//   icg-email-outbox [--outbox <path>]...     (or set ICG_EMAIL_OUTBOX)
// With no outbox given, .email-outbox folders under the working directory are discovered automatically.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = Array.Empty<string>(),
    ContentRootPath = Directory.GetCurrentDirectory()
});

// stdout carries the MCP protocol, so all logging goes to stderr
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services.AddSingleton(OutboxLocator.FromArguments(args,
    Environment.GetEnvironmentVariable("ICG_EMAIL_OUTBOX"), Directory.GetCurrentDirectory()));
builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "icg-email-outbox", Version = typeof(OutboxLocator).Assembly.GetName().Version?.ToString() ?? "1.0.0" })
    .WithStdioServerTransport()
    .WithTools<EmailOutboxTools>();

await builder.Build().RunAsync();
