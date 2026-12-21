using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class GitRepositoryTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "cms-git-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (!Directory.Exists(_dir))
        {
            return;
        }

        // Git marks pack files read-only; clear that so the temp folder can be deleted.
        foreach (var file in Directory.GetFiles(_dir, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_dir, recursive: true);
    }

    private GitRepository NewRepository()
    {
        var repository = GitRepository.Init(_dir);
        // Local identity so commits work on a machine with no global git config.
        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("git", "config user.name Tester")
            { WorkingDirectory = _dir, CreateNoWindow = true })!.WaitForExit();
        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("git", "config user.email t@example.com")
            { WorkingDirectory = _dir, CreateNoWindow = true })!.WaitForExit();
        return repository;
    }

    [Fact]
    public void FindReturnsNullOutsideARepositoryAndTheRepositoryInside()
    {
        Directory.CreateDirectory(_dir);
        Assert.Null(GitRepository.Find(Path.Combine(_dir, "nope")));
        var repository = NewRepository();
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));

        var found = GitRepository.Find(Path.Combine(_dir, "sub"));

        Assert.NotNull(found);
        Assert.Equal(
            Path.GetFullPath(repository.Path).TrimEnd('\\', '/'),
            Path.GetFullPath(found!.Path).TrimEnd('\\', '/'),
            ignoreCase: true);
    }

    [Fact]
    public void StatusStageUnstageCommitAndLogWorkEndToEnd()
    {
        var repository = NewRepository();
        File.WriteAllText(Path.Combine(_dir, "a.c"), "int a;\n");
        File.WriteAllText(Path.Combine(_dir, "b c.txt"), "spaces in name\n");

        var untracked = repository.Status();
        Assert.Equal(2, untracked.Count);
        Assert.All(untracked, change => Assert.True(change.IsUntracked));
        Assert.Contains(untracked, change => change.Path == "b c.txt");

        repository.Stage(["a.c"]);
        var afterStage = repository.Status();
        Assert.True(afterStage.Single(c => c.Path == "a.c").IsStaged);
        Assert.Equal("Added", afterStage.Single(c => c.Path == "a.c").Description);

        repository.Unstage(["a.c"]);
        Assert.True(repository.Status().Single(c => c.Path == "a.c").IsUntracked);

        repository.Stage(["a.c"]);
        var hash = repository.Commit("Add a.c");
        Assert.Matches("^[0-9a-f]{7,}$", hash);
        Assert.Equal("Add a.c", repository.Log().Single().Subject);
        Assert.Single(repository.Status());
    }

    [Fact]
    public void DiffShowsStagedAndWorkingTreeChanges()
    {
        var repository = NewRepository();
        var file = Path.Combine(_dir, "a.c");
        File.WriteAllText(file, "one\n");
        repository.Stage(["a.c"]);
        repository.Commit("first");

        File.WriteAllText(file, "one\ntwo\n");
        var work = repository.Status().Single();
        Assert.True(work.HasUnstagedChanges);
        Assert.Contains("+two", repository.Diff(work, staged: false));

        repository.Stage(["a.c"]);
        var staged = repository.Status().Single();
        Assert.Contains("+two", repository.Diff(staged, staged: true));
        Assert.Equal("Modified", staged.Description);
    }

    [Fact]
    public void CommitRequiresAMessageAndStagedChanges()
    {
        var repository = NewRepository();

        Assert.Throws<ArgumentException>(() => repository.Commit("  "));
        Assert.Throws<InvalidOperationException>(() => repository.Commit("nothing staged"));
    }

    [Fact]
    public void BranchNameWorksBeforeTheFirstCommit()
    {
        var repository = NewRepository();

        Assert.False(string.IsNullOrWhiteSpace(repository.CurrentBranch()));
    }

    [Theory]
    [InlineData("Mac.ROM", true)]
    [InlineData("disks/System.dsk", true)]
    [InlineData("release/HD6.hda", true)]
    [InlineData("cert.pfx", true)]
    [InlineData(".local-tools/x/y.c", true)]
    [InlineData("proj/.build/a.bin", true)]
    [InlineData("src/main.c", false)]
    [InlineData("docs/readme.md", false)]
    public void RiskyPathsAreRecognized(string path, bool risky) =>
        Assert.Equal(risky, GitRepository.FindRiskyPaths([path]).Count == 1);
}
