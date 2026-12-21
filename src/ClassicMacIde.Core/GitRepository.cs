using System.Diagnostics;
using System.Text;

namespace ClassicMacIde.Core;

/// <summary>One changed path in <c>git status</c>.</summary>
public sealed record GitChange(string Path, char Index, char WorkTree)
{
    public bool IsStaged => Index is not (' ' or '?' or '!');

    public bool IsUntracked => Index == '?' && WorkTree == '?';

    public bool HasUnstagedChanges => WorkTree is not (' ' or '!');

    /// <summary>A short label such as <c>Modified</c>, <c>Added</c> or <c>Untracked</c>.</summary>
    public string Description
    {
        get
        {
            var code = IsUntracked ? '?' : (IsStaged ? Index : WorkTree);
            return code switch
            {
                'M' => "Modified",
                'A' => "Added",
                'D' => "Deleted",
                'R' => "Renamed",
                'C' => "Copied",
                'U' => "Conflict",
                '?' => "Untracked",
                _ => "Changed",
            };
        }
    }
}

public sealed record GitCommitInfo(string Hash, string Subject, string Author, string When);

/// <summary>
/// A thin wrapper over the <c>git</c> command line for the IDE's source
/// control window. Every command runs in the repository folder; nothing is
/// ever pushed or force-modified by this class.
/// </summary>
public sealed class GitRepository
{
    private static readonly string[] RiskyExtensions =
        [".rom", ".dsk", ".hda", ".img", ".iso", ".dmg", ".pfx", ".p12", ".key", ".pem"];

    public GitRepository(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = System.IO.Path.GetFullPath(path);
    }

    public string Path { get; }

    /// <summary>Finds the repository that contains <paramref name="folder"/>, or null.</summary>
    public static GitRepository? Find(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var probe = new GitRepository(folder);
        var (code, output) = probe.Run("rev-parse", "--show-toplevel");
        return code == 0 && Directory.Exists(output.Trim())
            ? new GitRepository(output.Trim())
            : null;
    }

    /// <summary>Creates a repository in <paramref name="folder"/> (used by "Create repository").</summary>
    public static GitRepository Init(string folder)
    {
        Directory.CreateDirectory(folder);
        var repository = new GitRepository(folder);
        repository.RunChecked("init");
        return repository;
    }

    public string CurrentBranch()
    {
        var (code, output) = Run("rev-parse", "--abbrev-ref", "HEAD");
        if (code == 0)
        {
            return output.Trim();
        }

        // A repository with no commits yet.
        var (_, symbolic) = Run("symbolic-ref", "--short", "HEAD");
        return symbolic.Trim();
    }

    public IReadOnlyList<GitChange> Status()
    {
        var output = RunChecked("status", "--porcelain=v1", "-z", "--untracked-files=all");
        var changes = new List<GitChange>();
        var entries = output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            if (entry.Length < 4)
            {
                continue;
            }

            var index = entry[0];
            var workTree = entry[1];
            changes.Add(new GitChange(entry[3..], index, workTree));
            if (index is 'R' or 'C')
            {
                i++; // the original path follows as a separate entry
            }
        }

        return changes;
    }

    public void Stage(IEnumerable<string> paths) =>
        RunChecked(["add", "--", .. paths]);

    public void Unstage(IEnumerable<string> paths) =>
        RunChecked(["reset", "-q", "--", .. paths]);

    /// <summary>Commits the staged changes and returns the short hash.</summary>
    public string Commit(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A commit message is required.", nameof(message));
        }

        RunChecked("commit", "-m", message.Trim());
        return RunChecked("rev-parse", "--short", "HEAD").Trim();
    }

    /// <summary>Returns the diff of a path (staged or working tree). Untracked files show their content.</summary>
    public string Diff(GitChange change, bool staged)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.IsUntracked)
        {
            var full = System.IO.Path.Combine(Path, change.Path);
            return File.Exists(full) && new FileInfo(full).Length < 512 * 1024
                ? "(new file)\n" + File.ReadAllText(full)
                : "(new file)";
        }

        var (_, output) = staged
            ? Run("diff", "--cached", "--", change.Path)
            : Run("diff", "--", change.Path);
        return output;
    }

    public IReadOnlyList<GitCommitInfo> Log(int count = 20)
    {
        var (code, output) = Run("log", $"-{Math.Clamp(count, 1, 200)}", "--pretty=format:%h%x1f%s%x1f%an%x1f%ar");
        if (code != 0)
        {
            return [];
        }

        return output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\x1f'))
            .Where(parts => parts.Length == 4)
            .Select(parts => new GitCommitInfo(parts[0], parts[1], parts[2], parts[3]))
            .ToArray();
    }

    /// <summary>
    /// Paths that should not normally be committed: ROMs, disk images,
    /// certificates and keys, and local tool folders.
    /// </summary>
    public static IReadOnlyList<string> FindRiskyPaths(IEnumerable<string> paths) =>
        paths.Where(path =>
            RiskyExtensions.Contains(System.IO.Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) ||
            path.Replace('\\', '/').Split('/').Any(part =>
                part is ".local-tools" or ".build" or ".vs"))
            .ToArray();

    private string RunChecked(params string[] arguments)
    {
        var (code, output) = Run(arguments);
        if (code != 0)
        {
            throw new InvalidOperationException(
                $"git {arguments[0]} failed: {output.Trim()}");
        }

        return output;
    }

    private (int ExitCode, string Output) Run(params string[] arguments)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = Path,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("-c");
        info.ArgumentList.Add("core.quotepath=false");
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["GIT_TERMINAL_PROMPT"] = "0";
        using var process = Process.Start(info) ??
            throw new InvalidOperationException("git did not start.");
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, process.ExitCode == 0 ? output : output + error.Result);
    }
}
