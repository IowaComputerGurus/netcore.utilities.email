using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace ICG.NetCore.Utilities.Email;

/// <summary>
///     An <see cref="IEmailOutbox" /> that writes each captured message to disk so that developers, tools and AI agents
///     can inspect it without any special tooling.
/// </summary>
/// <remarks>
///     For every message the following files are written, sharing a <c>{timestamp}_{id}</c> prefix:
///     <list type="bullet">
///         <item><c>.json</c> – message metadata (always written last; its presence means the message is complete)</item>
///         <item><c>.html</c> – the rendered HTML body, viewable in a browser</item>
///         <item><c>.eml</c> or <c>.payload.json</c> – the provider-native message, when available</item>
///     </list>
///     A <c>.gitignore</c> is created in the folder so captured messages are never committed.
/// </remarks>
public class FileSystemEmailOutbox : IEmailOutbox
{
    private const string MetadataExtension = ".json";
    private const string HtmlExtension = ".html";

    /// <summary>
    ///     JSON serializer settings used for the metadata files
    /// </summary>
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly int _maxMessages;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>
    ///     Creates a new file system outbox
    /// </summary>
    /// <param name="directory">The absolute folder to write messages to</param>
    /// <param name="maxMessages">Maximum messages to retain, 0 for unlimited</param>
    public FileSystemEmailOutbox(string directory, int maxMessages = 500)
    {
        if (string.IsNullOrWhiteSpace(directory))
            throw new ArgumentNullException(nameof(directory));
        Directory = directory;
        _maxMessages = maxMessages;
    }

    /// <summary>
    ///     The folder messages are written to
    /// </summary>
    public string Directory { get; }

    /// <inheritdoc />
    public async Task SaveAsync(CapturedEmail email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        if (!IsSafeId(email.Id))
            throw new ArgumentException("Captured email id may only contain letters, digits, '-' and '_'", nameof(email));

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            EnsureDirectory();
            var prefix = Path.Combine(Directory, $"{email.CapturedAtUtc.UtcDateTime:yyyyMMdd'T'HHmmssfff}_{email.Id}");

            await File.WriteAllTextAsync(prefix + HtmlExtension, email.HtmlBody ?? string.Empty, cancellationToken);
            if (!string.IsNullOrEmpty(email.RawContent))
                await File.WriteAllTextAsync(prefix + RawExtension(email.RawContentType), email.RawContent,
                    cancellationToken);

            //Metadata last, it acts as the index entry
            await File.WriteAllTextAsync(prefix + MetadataExtension, JsonSerializer.Serialize(email, JsonOptions),
                cancellationToken);

            Prune();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CapturedEmail>> ListAsync(int? take = null,
        CancellationToken cancellationToken = default)
    {
        var results = new List<CapturedEmail>();
        foreach (var file in MetadataFiles().OrderByDescending(Path.GetFileName, StringComparer.Ordinal))
        {
            if (take.HasValue && results.Count >= take.Value)
                break;
            var email = await ReadMetadataAsync(file, cancellationToken);
            if (email != null)
                results.Add(email);
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<CapturedEmail> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!IsSafeId(id) || !System.IO.Directory.Exists(Directory))
            return null;

        var file = System.IO.Directory.GetFiles(Directory, $"*_{id}{MetadataExtension}").FirstOrDefault();
        if (file == null)
            return null;

        var email = await ReadMetadataAsync(file, cancellationToken);
        if (email == null)
            return null;

        var prefix = file[..^MetadataExtension.Length];
        var htmlFile = prefix + HtmlExtension;
        if (email.HtmlBody == null && File.Exists(htmlFile))
            email.HtmlBody = await File.ReadAllTextAsync(htmlFile, cancellationToken);
        var rawFile = prefix + RawExtension(email.RawContentType);
        if (email.RawContentType != null && File.Exists(rawFile))
            email.RawContent = await File.ReadAllTextAsync(rawFile, cancellationToken);
        return email;
    }

    /// <inheritdoc />
    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            if (!System.IO.Directory.Exists(Directory))
                return;
            foreach (var file in System.IO.Directory.GetFiles(Directory)
                         .Where(f => Path.GetFileName(f) != ".gitignore"))
                File.Delete(file);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    ///     Returns the file extension used for a provider-native payload of the given content type
    /// </summary>
    public static string RawExtension(string contentType) => contentType switch
    {
        "message/rfc822" => ".eml",
        "application/json" => ".payload.json",
        _ => ".raw.txt"
    };

    /// <summary>
    ///     Returns <c>true</c> when the id is 1-64 characters of letters, digits, '-' or '_' (safe to use in a file name)
    /// </summary>
    public static bool IsSafeId(string id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private IEnumerable<string> MetadataFiles()
    {
        if (!System.IO.Directory.Exists(Directory))
            return Enumerable.Empty<string>();
        return System.IO.Directory.GetFiles(Directory, "*" + MetadataExtension)
            .Where(f => !f.EndsWith(".payload.json", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<CapturedEmail> ReadMetadataAsync(string file, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(file);
            return await JsonSerializer.DeserializeAsync<CapturedEmail>(stream, JsonOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

    private void EnsureDirectory()
    {
        System.IO.Directory.CreateDirectory(Directory);
        var gitIgnore = Path.Combine(Directory, ".gitignore");
        if (!File.Exists(gitIgnore))
            File.WriteAllText(gitIgnore,
                "# Captured emails from ICG.NetCore.Utilities.Email - never commit these\n*\n");
    }

    private void Prune()
    {
        if (_maxMessages <= 0)
            return;
        var stale = MetadataFiles().OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Skip(_maxMessages);
        foreach (var metadataFile in stale)
        {
            var prefix = Path.GetFileName(metadataFile)[..^MetadataExtension.Length];
            foreach (var file in System.IO.Directory.GetFiles(Directory, prefix + ".*"))
                File.Delete(file);
        }
    }
}
