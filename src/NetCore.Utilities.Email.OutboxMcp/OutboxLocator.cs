using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ICG.NetCore.Utilities.Email.OutboxMcp;

/// <summary>
///     Finds the email outbox folders to read. Explicit folders (<c>--outbox</c> / <c>ICG_EMAIL_OUTBOX</c>) win;
///     otherwise <c>.email-outbox</c> folders are discovered under the working directory on every call, so outboxes
///     created after the server started are picked up.
/// </summary>
public class OutboxLocator
{
    /// <summary>
    ///     The default outbox folder name written by ICG.NetCore.Utilities.Email
    /// </summary>
    public const string DefaultFolderName = ".email-outbox";

    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "node_modules", ".git", ".vs", ".idea", "packages", "TestResults"
    };

    private readonly IReadOnlyList<string> _explicitDirectories;
    private readonly string _searchRoot;
    private readonly int _maxDepth;

    /// <summary>
    ///     Creates a locator
    /// </summary>
    /// <param name="explicitDirectories">Folders given on the command line or in the environment</param>
    /// <param name="searchRoot">Where to discover outboxes when none are given explicitly</param>
    /// <param name="maxDepth">How many folder levels below <paramref name="searchRoot" /> to search</param>
    public OutboxLocator(IEnumerable<string> explicitDirectories, string searchRoot, int maxDepth = 5)
    {
        _explicitDirectories = (explicitDirectories ?? Enumerable.Empty<string>())
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => Path.GetFullPath(d, searchRoot))
            .Distinct()
            .ToList();
        _searchRoot = searchRoot;
        _maxDepth = maxDepth;
    }

    /// <summary>
    ///     Builds a locator from command line arguments (<c>--outbox &lt;path&gt;</c>, repeatable, or
    ///     <c>--outbox=&lt;path&gt;</c>) and the <c>ICG_EMAIL_OUTBOX</c> environment variable (paths separated by the
    ///     platform path separator).
    /// </summary>
    public static OutboxLocator FromArguments(string[] args, string environmentValue, string workingDirectory)
    {
        var directories = new List<string>();
        var expectingValue = false;
        foreach (var arg in args)
        {
            if (expectingValue)
            {
                directories.Add(arg);
                expectingValue = false;
            }
            else if (arg == "--outbox")
                expectingValue = true;
            else if (arg.StartsWith("--outbox=", StringComparison.Ordinal))
                directories.Add(arg["--outbox=".Length..]);
        }

        if (!string.IsNullOrWhiteSpace(environmentValue))
            directories.AddRange(environmentValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));

        return new OutboxLocator(directories, workingDirectory);
    }

    /// <summary>
    ///     <c>true</c> when the folders were given explicitly rather than discovered
    /// </summary>
    public bool IsExplicit => _explicitDirectories.Count > 0;

    /// <summary>
    ///     The folder searched when no folders are given explicitly
    /// </summary>
    public string SearchRoot => _searchRoot;

    /// <summary>
    ///     Returns the outbox folders to read
    /// </summary>
    public IReadOnlyList<string> GetDirectories()
    {
        if (IsExplicit)
            return _explicitDirectories;

        var found = new List<string>();
        Discover(_searchRoot, 0, found);
        return found;
    }

    private void Discover(string directory, int depth, List<string> found)
    {
        IEnumerable<string> children;
        try
        {
            children = Directory.EnumerateDirectories(directory);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        foreach (var child in children)
        {
            var name = Path.GetFileName(child);
            if (string.Equals(name, DefaultFolderName, StringComparison.OrdinalIgnoreCase))
                found.Add(child);
            else if (depth < _maxDepth && !SkippedFolders.Contains(name) && !name.StartsWith('.'))
                Discover(child, depth + 1, found);
        }
    }
}
