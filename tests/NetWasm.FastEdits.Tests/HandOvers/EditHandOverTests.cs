// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Nwc;
using NetWasm.FastEdits.Placing;

namespace NetWasm.FastEdits.Tests.HandOvers;

// With real files and the real lock. nwc and what is placed are stand-ins, which note what happens and in which order.
public sealed class EditHandOverTests : IDisposable, INwcRunner, IEditPlacementPlanner, IEditPlacer
{
    private static readonly EmittedAssembly Assembly = new([1, 2], [3], []);
    private static readonly EditPlacement Placement = new([], []);

    private readonly TestFolder _folder = new();
    private readonly EditBuild _build;
    private readonly EditHandOver _handOver;
    private readonly List<string> _did = [];
    private Action _whileNwcWorks = static () => { };
    private string _edit = "";
    private bool _failsToPlace;

    public EditHandOverTests()
    {
        var note = _folder.Write("edits/fast-edit.json", "{}");
        _build = new(Path.GetDirectoryName(note)!, ImmutableDictionary<string, FileState>.Empty.Add(note, new FileStateReader().Read(note)!.Value), "App",
            new("nwc", [], "", ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", ""));
        _handOver = new(new FileLocker(new FileLockFactory(), TimeProvider.System), new InputChecker(new FileStateReader()), new EditFolderWriter(new AssemblyFolderWriter()), new EditFolderCleaner(), this, this, this);
    }

    private string Lock => Path.Combine(_build.Folder, EditLockNames.Edit);

    private string[] Edits => [.. Directory.GetDirectories(_build.Folder).Select(static path => Path.GetFileName(path)).Order()];

    public void Dispose() => _folder.Dispose();

    async Task<ImmutableArray<string>?> INwcRunner.RunAsync(NwcCommand command, string edit, Func<Task<bool>> mayKeep, CancellationToken cancellationToken)
    {
        Assert.Same(_build.Nwc, command);
        _edit = edit;
        _did.Add("nwc");
        // No build can write now.
        Assert.Null(new FileLockFactory().Create(Lock));
        Assert.Equal([1, 2], File.ReadAllBytes(Path.Combine(_build.Folder, edit, "App.dll")));
        Assert.Equal([3], File.ReadAllBytes(Path.Combine(_build.Folder, edit, "App.pdb")));
        _whileNwcWorks();
        cancellationToken.ThrowIfCancellationRequested();
        if (!await mayKeep()) return null;
        _did.Add("keep");
        return ["one"];
    }

    EditPlacement IEditPlacementPlanner.Plan(string folder, EditSite site)
    {
        Assert.Equal((Path.Combine(_build.Folder, _edit), _build.Site), (folder, site));
        _did.Add("plan");
        return Placement;
    }

    void IEditPlacer.Place(EditPlacement placement)
    {
        Assert.Same(Placement, placement);
        _did.Add("place");
        if (_failsToPlace) throw new IOException("no space");
    }

    private Task<ImmutableArray<string>?> HandOver(Func<Task<bool>>? mayPlace = null, CancellationToken? stop = null) => _handOver.HandOverAsync(_build, Assembly, mayPlace ?? (() =>
    {
        _did.Add("ask");
        return Task.FromResult(true);
    }), stop ?? TestContext.Current.CancellationToken);

    [Fact]
    public async Task AnEditIsPlacedBeforeItIsKept()
    {
        Assert.Equal(["one"], (await HandOver())!.Value);

        Assert.Equal(["nwc", "plan", "ask", "place", "keep"], _did);
        // The lock is free again.
        using var free = new FileLockFactory().Create(Lock);
        Assert.NotNull(free);
    }

    // The next build has to run nwc again, and sees by the folder that there was an edit.
    [Fact]
    public async Task OnlyTheEditOfThePageStaysOnTheDisk()
    {
        _folder.Write("edits/own/file", "");
        await HandOver();
        var first = _edit;
        Assert.Equal(new[] { first, "own" }.Order(), Edits);

        Assert.Null(await HandOver(static () => Task.FromResult(false)));
        Assert.NotEqual(first, _edit);
        Assert.Equal(new[] { first, "own" }.Order(), Edits);

        await HandOver();
        Assert.Equal(new[] { _edit, "own" }.Order(), Edits);
    }

    [Fact]
    public async Task AnEditThatMayNotBePlacedIsNot()
    {
        Assert.Null(await HandOver(static () => Task.FromResult(false)));

        Assert.Equal(["nwc", "plan"], _did);
    }

    // The build deletes the note first, and waits for the lock then.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABuildThatStartsComesFirst(bool isLater)
    {
        void Start() => File.Delete(_build.Note.Keys.Single());
        if (isLater) _whileNwcWorks = Start;
        else Start();

        await Assert.ThrowsAsync<BuildNeededException>(() => HandOver());

        Assert.Equal(isLater ? ["nwc", "plan", "ask"] : [], _did);
    }

    [Fact]
    public async Task WithoutTheLockABuildIsNeeded()
    {
        var handOver = new EditHandOver(new NoLock(), new InputChecker(new FileStateReader()), new EditFolderWriter(new AssemblyFolderWriter()), new EditFolderCleaner(), this, this, this);

        await Assert.ThrowsAsync<BuildNeededException>(() => handOver.HandOverAsync(_build, Assembly, static () => Task.FromResult(true), TestContext.Current.CancellationToken));

        Assert.Empty(_did);
        Assert.Empty(Edits);
    }

    private sealed class FailingCleaner(Exception failure) : IEditFolderCleaner
    {
        public void Clean(string folder, string? but) => throw failure;
    }

    // As when a virus scanner still reads one of them. The page has the edit already.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OlderEditsThatCannotBeRemovedAreLeft(bool denied)
    {
        var cleaner = new FailingCleaner(denied ? new UnauthorizedAccessException() : new IOException());
        var handOver = new EditHandOver(new FileLocker(new FileLockFactory(), TimeProvider.System), new InputChecker(new FileStateReader()), new EditFolderWriter(new AssemblyFolderWriter()), cleaner, this, this, this);

        Assert.Equal(["one"], (await handOver.HandOverAsync(_build, Assembly, static () => Task.FromResult(true), TestContext.Current.CancellationToken))!.Value);

        Assert.Equal([_edit], Edits);
    }

    // A part of it can be there, so the next build must run nwc.
    [Fact]
    public async Task AnEditThatIsPlacedInPartStays()
    {
        _failsToPlace = true;

        await Assert.ThrowsAsync<IOException>(() => HandOver());

        Assert.Equal([_edit], Edits);
    }

    // Windows does not let anybody delete it.
    [Fact]
    public async Task ALockWhoseFileIsGoneIsNone()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A locked file cannot be deleted there.");
        _whileNwcWorks = () => File.Delete(Lock);

        await Assert.ThrowsAsync<BuildNeededException>(() => HandOver());

        Assert.Equal(["nwc", "plan", "ask"], _did);
    }

    [Fact]
    public async Task LetsTheLockGoIfItIsStopped()
    {
        using var stop = new CancellationTokenSource();
        _whileNwcWorks = stop.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => HandOver(stop: stop.Token));

        Assert.Empty(Edits);
        _whileNwcWorks = static () => { };
        Assert.NotNull(await HandOver());
        Assert.Equal([_edit], Edits);
    }

    [Fact]
    public void OnlyTheUserCanOpenAnEdit()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The build's folder has an access list there.");
        var edit = Path.Combine(_build.Folder, new EditFolderWriter(new AssemblyFolderWriter()).Write(_build, Assembly));

        if (OperatingSystem.IsWindows()) return;
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(edit));
        Assert.All(Directory.GetFiles(edit), static file =>
        {
            if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        });
    }

    // A project that was cleaned stays clean until its build.
    [Fact]
    public void MakesNoFolderButThatOfAnEdit()
    {
        var gone = _build with { Folder = Path.Combine(_folder.Root, "gone") };

        Assert.Throws<BuildNeededException>(() => new EditFolderWriter(new AssemblyFolderWriter()).Write(gone, Assembly));

        Assert.False(Directory.Exists(gone.Folder));
    }

    [Fact]
    public async Task NeedsAllItIsGiven()
    {
        static Task<bool> No() => Task.FromResult(false);
        var stop = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<ArgumentNullException>("build", () => _handOver.HandOverAsync(null!, Assembly, No, stop));
        await Assert.ThrowsAsync<ArgumentNullException>("assembly", () => _handOver.HandOverAsync(_build, null!, No, stop));
        await Assert.ThrowsAsync<ArgumentNullException>("mayPlace", () => _handOver.HandOverAsync(_build, Assembly, null!, stop));
        Assert.Throws<ArgumentNullException>("build", static () => new EditFolderWriter(new AssemblyFolderWriter()).Write(null!, Assembly));
        Assert.Throws<ArgumentNullException>("assembly", () => new EditFolderWriter(new AssemblyFolderWriter()).Write(_build, null!));
        Assert.Throws<ArgumentException>("folder", static () => new EditFolderCleaner().Clean("", null));
    }

    private sealed class NoLock : IFileLocker
    {
        public IFileLock? Lock(string path, TimeSpan limit) => null;
    }
}
