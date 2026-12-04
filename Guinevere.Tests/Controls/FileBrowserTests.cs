using System.Runtime.CompilerServices;
using Guinevere.Tests.Mocks;

namespace Guinevere.Tests.Controls;

/// <summary>
/// Covers the model behind the studio's file dialog: what a directory lists, how it is ordered,
/// filtered and searched, where the history goes, and what it does with a folder or a link it cannot
/// read — a picker that throws on one unreadable entry is worse than no picker.
/// </summary>
public sealed class FileBrowserTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"turian-filebrowser-{Guid.NewGuid():N}");
    readonly FileBrowser _browser = new();

    /// <summary>A small tree: two folders, three files of different sizes, and a hidden one of each.</summary>
    public FileBrowserTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "beta"));
        Directory.CreateDirectory(Path.Combine(_root, "Alpha"));
        Directory.CreateDirectory(Path.Combine(_root, ".hidden"));
        File.WriteAllText(Path.Combine(_root, "big.png"), new string('x', 5000));
        File.WriteAllText(Path.Combine(_root, "mid.PNG"), new string('x', 100));
        File.WriteAllText(Path.Combine(_root, "small.txt"), "hi");

        _browser.NavigateAsync(_root, TestContext.Current.CancellationToken).AsTask().GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    string Names() => string.Join(",", _browser.Entries.Select(static entry => entry.Name));

    /// <summary>Directories lead whatever the column, and hidden entries are left out.</summary>
    [Fact]
    public void DirectoriesLeadAndHiddenEntriesAreLeftOut() =>
        Assert.Equal("Alpha,beta,big.png,mid.PNG,small.txt", Names());

    /// <summary>The hidden toggle brings back dot-files without disturbing the order.</summary>
    [Fact]
    public void TheHiddenToggleBringsBackDotFiles()
    {
        _browser.ShowHidden = true;

        Assert.Equal(".hidden,Alpha,beta,big.png,mid.PNG,small.txt", Names());
    }

    /// <summary>Sorting by the column already in use reverses it, which is what clicking it twice does.</summary>
    [Fact]
    public void SortingTheSameColumnTwiceReversesIt()
    {
        _browser.SortBy(FileSortColumn.Name);

        Assert.Equal("beta,Alpha,small.txt,mid.PNG,big.png", Names());
    }

    /// <summary>Another column sorts the files by it while the directories stay in front.</summary>
    [Fact]
    public void AnotherColumnStillKeepsDirectoriesInFront()
    {
        _browser.SortBy(FileSortColumn.Size);

        Assert.Equal("Alpha,beta,small.txt,mid.PNG,big.png", Names());
    }

    /// <summary>A filter matches extensions case-insensitively and never hides a folder.</summary>
    [Fact]
    public void AFilterMatchesCaseInsensitivelyAndSparesFolders()
    {
        _browser.Filter = FileDialogFilter.Of("Images", ".png");

        Assert.Equal("Alpha,beta,big.png,mid.PNG", Names());
    }

    /// <summary>The search box matches any part of a name, regardless of case.</summary>
    [Fact]
    public void SearchMatchesAnyPartOfANameRegardlessOfCase()
    {
        _browser.Search = "ALP";

        Assert.Equal("Alpha", Names());
    }

    /// <summary>Back and forward walk the history the way a browser's buttons do.</summary>
    [Fact]
    public async Task BackAndForwardWalkTheHistory()
    {
        var child = Path.Combine(_root, "beta");
        await _browser.NavigateAsync(child, TestContext.Current.CancellationToken);
        Assert.True(_browser.CanGoBack);
        Assert.False(_browser.CanGoForward);

        await _browser.GoBackAsync(TestContext.Current.CancellationToken);
        Assert.Equal(_root, _browser.CurrentPath);
        Assert.True(_browser.CanGoForward);

        await _browser.GoForwardAsync(TestContext.Current.CancellationToken);
        Assert.Equal(child, _browser.CurrentPath);

        await _browser.GoUpAsync(TestContext.Current.CancellationToken);
        Assert.Equal(_root, _browser.CurrentPath);
    }

    /// <summary>
    /// A file resolves to the folder holding it, which is what lets a dialog open on the path of
    /// something already chosen.
    /// </summary>
    [Fact]
    public async Task AFilePathOpensTheFolderHoldingIt()
    {
        Assert.True(await _browser.NavigateAsync(Path.Combine(_root, "small.txt"),
            TestContext.Current.CancellationToken));
        Assert.Equal(_root, _browser.CurrentPath);
    }

    /// <summary>A path that is not there is refused, leaving the listing where it was.</summary>
    [Fact]
    public async Task APathThatIsNotThereIsRefused()
    {
        Assert.False(await _browser.NavigateAsync(Path.Combine(_root, "nowhere"),
            TestContext.Current.CancellationToken));
        Assert.Equal(_root, _browser.CurrentPath);
    }

    /// <summary>A new folder appears in the listing; a name already taken or empty is refused.</summary>
    [Fact]
    public async Task CreatingAFolderListsItAndRefusesATakenName()
    {
        Assert.Equal(Path.Combine(_root, "Made"),
            await _browser.CreateFolderAsync("Made", TestContext.Current.CancellationToken));
        Assert.Contains("Made", Names(), StringComparison.Ordinal);

        Assert.Null(await _browser.CreateFolderAsync("Made", TestContext.Current.CancellationToken));
        Assert.NotNull(_browser.Error);
        Assert.Null(await _browser.CreateFolderAsync(" ", TestContext.Current.CancellationToken));
    }

    /// <summary>The breadcrumbs run from the filesystem root to the directory being shown.</summary>
    [Fact]
    public void BreadcrumbsRunFromTheRootToHere()
    {
        var crumbs = _browser.Breadcrumbs();

        Assert.Equal(Path.GetPathRoot(_root), crumbs[0].Path);
        Assert.Equal(_root, crumbs[^1].Path);
    }

    /// <summary>Sizes are shown in whole units, and something without one shows nothing.</summary>
    [Theory]
    [InlineData(-1L, "")]
    [InlineData(0L, "0 B")]
    [InlineData(999L, "999 B")]
    [InlineData(5000L, "4.9 KB")]
    [InlineData(1048576L, "1 MB")]
    public void SizesAreShownInWholeUnits(long bytes, string expected) =>
        Assert.Equal(expected, FileBrowser.FormatSize(bytes));

    /// <summary>A folder the user cannot read reports the reason instead of throwing.</summary>
    [Fact]
    public async Task AnUnreadableFolderReportsInsteadOfThrowing()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var locked = Path.Combine(_root, "locked");
        Directory.CreateDirectory(locked);
        File.SetUnixFileMode(locked, UnixFileMode.None);

        try
        {
            Assert.False(await _browser.NavigateAsync(locked, TestContext.Current.CancellationToken));

            Assert.NotNull(_browser.Error);
        }
        finally
        {
            File.SetUnixFileMode(locked,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>
    /// A link with nothing at the other end is listed like any other entry: reading its length is
    /// what throws, and one broken link must not cost the whole listing.
    /// </summary>
    [Fact]
    public async Task ADanglingLinkIsStillListed()
    {
        try
        {
            File.CreateSymbolicLink(Path.Combine(_root, "dangling"), Path.Combine(_root, "gone"));
        }
        catch (IOException error) when (OperatingSystem.IsWindows() && error.HResult == unchecked((int)0x80070522))
        {
            throw Xunit.Sdk.SkipException.ForSkip("Creating symbolic links requires Windows Developer Mode or privileges.");
        }

        await _browser.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Null(_browser.Error);
        Assert.Contains("dangling", Names(), StringComparison.Ordinal);
    }

    /// <summary>An injected provider may complete later without blocking the frame that started it.</summary>
    [Fact]
    public async Task NavigationUsesTheInjectedProviderAsynchronously()
    {
        var provider = new DelayedFileSystem();
        var virtualBrowser = new FileBrowser(provider);

        var navigation = virtualBrowser.NavigateAsync("virtual", TestContext.Current.CancellationToken);

        Assert.False(navigation.IsCompleted);
        Assert.True(virtualBrowser.IsLoading);
        provider.Complete([new FileEntry("/virtual/asset.png", "asset.png", false, 42, DateTime.MinValue)]);
        Assert.True(await navigation);
        Assert.Equal("asset.png", Assert.Single(virtualBrowser.Entries).Name);
        Assert.False(virtualBrowser.IsLoading);
    }

    /// <summary>Equal sizes fall back to the name, whatever order the provider listed them in.</summary>
    [Fact]
    public async Task EqualSizesAreOrderedByNameNotByEnumeration()
    {
        var provider = new DelayedFileSystem();
        var virtualBrowser = new FileBrowser(provider);
        var navigation = virtualBrowser.NavigateAsync("virtual", TestContext.Current.CancellationToken);
        provider.Complete([
            new FileEntry("/virtual/beta", "beta", true, -1, DateTime.MinValue),
            new FileEntry("/virtual/Alpha", "Alpha", true, -1, DateTime.MinValue),
        ]);
        await navigation;

        virtualBrowser.SortBy(FileSortColumn.Size);
        Assert.Equal("Alpha,beta", string.Join(",", virtualBrowser.Entries.Select(static entry => entry.Name)));
        virtualBrowser.SortBy(FileSortColumn.Modified);
        Assert.Equal("Alpha,beta", string.Join(",", virtualBrowser.Entries.Select(static entry => entry.Name)));
    }

    /// <summary>A folder that cannot be opened says so in words, and the listing stays where it was.</summary>
    [Fact]
    public async Task ADeniedFolderReportsThatThereIsNoPermission()
    {
        var tree = new InMemoryFileDialogFileSystem().AddDirectory("open").AddDirectory("locked").Deny("locked");
        var browser = new FileBrowser(tree);
        await browser.NavigateAsync(tree.P("open"), TestContext.Current.CancellationToken);

        Assert.False(await browser.NavigateAsync(tree.P("locked"), TestContext.Current.CancellationToken));

        Assert.Equal($"No permission to open '{tree.P("locked")}'.", browser.Error);
        Assert.Equal(tree.P("open"), browser.CurrentPath);
        browser.ClearError();
        Assert.Null(browser.Error);
    }

    /// <summary>A read that outlives the folder it was started for must not replace the new folder's listing.</summary>
    [Fact]
    public async Task ASlowRefreshDoesNotOverwriteALaterNavigation()
    {
        var tree = new InMemoryFileDialogFileSystem().AddFile("old.txt").AddFile("docs", "new.txt");
        var browser = new FileBrowser(tree);
        await browser.NavigateAsync(tree.Root, TestContext.Current.CancellationToken);
        var release = new TaskCompletionSource();
        tree.Gate = release.Task;
        var refresh = browser.RefreshAsync(TestContext.Current.CancellationToken).AsTask();

        tree.Gate = null;
        await browser.NavigateAsync(tree.P("docs"), TestContext.Current.CancellationToken);
        release.SetResult();
        await refresh;

        Assert.Equal(tree.P("docs"), browser.CurrentPath);
        Assert.Equal("new.txt", Assert.Single(browser.Entries).Name);
    }

    /// <summary>The state the UI reads every frame is readable while another thread navigates.</summary>
    [Fact]
    public async Task TheListingCanBeReadWhileAnotherThreadNavigates()
    {
        var tree = new InMemoryFileDialogFileSystem().AddFile("a", "x.txt").AddFile("b", "y.txt");
        var browser = new FileBrowser(tree);
        await browser.NavigateAsync(tree.P("a"), TestContext.Current.CancellationToken);
        var stop = new StrongBox<bool>(false);
        var reader = Task.Run(() =>
        {
            var torn = 0;
            while (!Volatile.Read(ref stop.Value))
            {
                var path = browser.CurrentPath;
                if (path.Length == 0 || browser.Entries is null || browser.CanGoBack && browser.CanGoForward)
                {
                    torn++;
                }
            }

            return torn;
        }, TestContext.Current.CancellationToken);

        for (var i = 0; i < 200; i++)
        {
            await Task.Run(() => browser.NavigateAsync(tree.P(i % 2 == 0 ? "b" : "a")).AsTask(),
                TestContext.Current.CancellationToken);
        }

        Volatile.Write(ref stop.Value, true);
        Assert.Equal(0, await reader);
    }

    /// <summary>Cancellation is available as an explicit result instead of relying on a null path.</summary>
    [Fact]
    public async Task ClosingReportsAnExplicitCancellationResult()
    {
        FileDialogResult? result = null;
        var state = new FileDialogState();
        await state.OpenAsync(new FileDialogRequest
        {
            Mode = FileDialogMode.OpenFile,
            StartPath = _root,
            OnClosed = value => result = value,
        }, TestContext.Current.CancellationToken);

        state.Close(null);

        Assert.True(Assert.IsType<FileDialogResult>(result).WasCancelled);
    }

    sealed class DelayedFileSystem : IFileDialogFileSystem
    {
        readonly TaskCompletionSource<IReadOnlyList<FileEntry>> _entries =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Complete(IReadOnlyList<FileEntry> result) => _entries.SetResult(result);

        public ValueTask<string?> ResolveDirectoryAsync(string path, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<string?>("/virtual");

        public ValueTask<IReadOnlyList<FileEntry>> EnumerateAsync(string path,
            CancellationToken cancellationToken = default) => new(_entries.Task);

        public ValueTask<string> CreateDirectoryAsync(string parentPath, string name,
            CancellationToken cancellationToken = default) => ValueTask.FromResult($"{parentPath}/{name}");

        public ValueTask<bool> FileExistsAsync(string path, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(false);

        public ValueTask<bool> DirectoryExistsAsync(string path, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(true);

        public string? GetParent(string path) => null;

        public IReadOnlyList<(string Label, string Path)> GetBreadcrumbs(string path) => [("virtual", path)];

        public ValueTask<IReadOnlyList<FilePlace>> GetPlacesAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IReadOnlyList<FilePlace>>([new FilePlace("Virtual", "/virtual")]);
    }
}
