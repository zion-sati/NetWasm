// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ProgramCopies;

namespace NetWasm.Compiler.Tests.ProgramCopies;

public sealed class CheckedCopierTests : IDisposable
{
    private const string Program = "nwc.exe", Library = "de/Texts.dll";
    private readonly CheckedCopier _copier = new(new FileContentComparer());
    private readonly RepeatedCopier _repeated = new(new CheckedCopier(new FileContentComparer()), TimeSpan.FromMilliseconds(100));
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-copies-").FullName;

    public CheckedCopierTests()
    {
        Directory.CreateDirectory(Copies);
        Directory.CreateDirectory(Path.Combine(_root, "from", "de"));
        File.WriteAllText(From(Program), "program");
        File.WriteAllText(From(Library), "texts");
    }

    private string Copies => Path.Combine(_root, "copies");

    private CopiedFile[] Files => [new(From(Program), Program), new(From(Library), Library)];

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void CopiesEveryFileOnce()
    {
        using (var held = _copier.Copy(Files, Copies)) Assert.NotNull(held);
        var written = File.GetLastWriteTimeUtc(To(Program)).AddDays(-1);
        File.SetLastWriteTimeUtc(To(Program), written);

        using var again = _copier.Copy(Files, Copies);

        Assert.NotNull(again);
        Assert.Equal(("program", "texts"), (File.ReadAllText(To(Program)), File.ReadAllText(To(Library))));
        Assert.Equal(written, File.GetLastWriteTimeUtc(To(Program)));
        Assert.Equal(2, Directory.GetFiles(Copies, "*", SearchOption.AllDirectories).Length);
    }

    // The name of the folder proves nothing.
    [Theory]
    [InlineData(Program, "Program")]
    [InlineData(Library, "")]
    [InlineData(Library, "texts and more")]
    public void ACopyWithOtherContentIsNotUsed(string name, string content)
    {
        _copier.Copy(Files, Copies)!.Dispose();
        File.WriteAllText(To(name), content);

        Assert.Null(_copier.Copy(Files, Copies));

        AssertIsFree(To(Program));
    }

    // Windows looks for a program's libraries beside it first.
    [Theory]
    [InlineData("version.dll")]
    [InlineData("de/version.dll")]
    [InlineData("other/version.dll")]
    [InlineData("0123456789abcdef0123456789abcdef.dll")]
    public void AFolderWithAnotherFileIsNotUsed(string name)
    {
        _copier.Copy(Files, Copies)!.Dispose();
        Directory.CreateDirectory(Path.GetDirectoryName(To(name))!);
        File.WriteAllText(To(name), "");

        Assert.Null(_copier.Copy(Files, Copies));
    }

    // Another process of the user puts it there after the first look, so there is a second one once every file is held.
    [Fact]
    public void AFileThatComesMeanwhileIsNotUsed()
    {
        var copier = new CheckedCopier(new Comparing(() => File.WriteAllText(To("version.dll"), "")));

        Assert.Null(copier.Copy(Files, Copies));

        AssertIsFree(To(Program));
    }

    // A build that finds it there compares it, and nobody waits for one that is still being written.
    [Fact]
    public async Task ACopyIsWholeOnceItHasItsName()
    {
        const int Size = 64 << 20;
        File.WriteAllBytes(From(Program), new byte[Size]);
        long? shortest = null;

        var copy = Task.Run(() => _copier.Copy([Files[0]], Copies), TestContext.Current.CancellationToken);
        while (!copy.IsCompleted)
        {
            if (new FileInfo(To(Program)) is { Exists: true, Length: < Size } file) shortest = file.Length;
        }
        using var held = await copy;

        Assert.NotNull(held);
        Assert.Null(shortest);
    }

    [Fact]
    public void AnotherFolderIsNotUsed()
    {
        Directory.CreateDirectory(To("0123456789abcdef0123456789abcdef.part"));

        Assert.Null(_copier.Copy(Files, Copies));
        Assert.False(File.Exists(To(Program)));
    }

    // Another process may be writing one, or have been ended while it did.
    [Fact]
    public void AnUnfinishedFileDoesNoHarm()
    {
        File.WriteAllText(To("0123456789abcdef0123456789abcdef.part"), "pro");

        using var held = _copier.Copy(Files, Copies);

        Assert.NotNull(held);
    }

    [Fact]
    public void ALinkIsNotUsed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !Environment.IsPrivilegedProcess, "Only an administrator can make one there.");
        var elsewhere = Directory.CreateDirectory(Path.Combine(_root, "elsewhere")).FullName;
        Directory.CreateSymbolicLink(To("de"), elsewhere);

        Assert.Null(_copier.Copy(Files, Copies));
        Assert.Empty(Directory.GetFiles(elsewhere));

        Directory.Delete(To("de"));
        File.CreateSymbolicLink(To(Program), From(Program));
        Assert.Null(_copier.Copy(Files, Copies));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../nwc.exe")]
    [InlineData("de/../../nwc.exe")]
    [InlineData("de\\..\\..\\nwc.exe")]
    [InlineData("de//nwc.exe")]
    [InlineData("/nwc.exe")]
    [InlineData("\\nwc.exe")]
    [InlineData("C:nwc.exe")]
    [InlineData("nwc.exe:stream")]
    [InlineData(".. /nwc.exe")]
    public void ANameThatMayLeadElsewhereIsRefused(string name)
    {
        Assert.Null(_copier.Copy([new(From(Program), name)], Copies));
        Assert.Empty(Directory.GetFileSystemEntries(Copies));
    }

    [Fact]
    public void AMissingSourceOrFolderIsAnError()
    {
        Assert.Throws<FileNotFoundException>(() => _copier.Copy([new(From("absent"), Program)], Copies));
        Assert.Empty(Directory.GetFileSystemEntries(Copies));
        Assert.Throws<FileNotFoundException>(() => _copier.Copy([Files[0], new(From("absent"), Library)], Copies));
        AssertIsFree(To(Program));
        Assert.Throws<DirectoryNotFoundException>(() => _copier.Copy(Files, Path.Combine(_root, "absent")));
        Assert.False(Directory.Exists(Path.Combine(_root, "absent")));
    }

    // Two builds may start one at the same time.
    [Fact]
    public async Task ManyAtOnceGetTheSameCopy()
    {
        for (var run = 0; run < 20; run++)
        {
            var folder = Directory.CreateDirectory(Path.Combine(_root, $"run{run}")).FullName;
            using var start = new Barrier(8);

            var held = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                return _repeated.Copy(Files, folder);
            }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

            Assert.All(held, Assert.NotNull);
            foreach (var one in held) one!.Dispose();
            Assert.Equal(["Texts.dll", Program], Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        }
    }

    // As while another build renames it to its place.
    [Fact]
    public void AFileInUseIsWaitedFor()
    {
        _copier.Copy(Files, Copies)!.Dispose();
        using var renamed = new FileStream(To(Library), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var tries = new List<Exception>();

        using var held = new RepeatedCopier(new Trying(_copier, failure =>
        {
            tries.Add(failure);
            if (tries.Count == 2) renamed.Dispose();
        }), TimeSpan.Zero).Copy(Files, Copies);

        Assert.NotNull(held);
        Assert.Equal([typeof(IOException), typeof(IOException)], tries.Select(static failure => failure.GetType()));
    }

    [Fact]
    public void NobodyChangesACopyThatIsHeld()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses it to everybody.");
        using (_copier.Copy(Files, Copies))
        {
            Assert.Throws<IOException>(() => File.WriteAllText(To(Program), "other"));
            Assert.ThrowsAny<IOException>(() => File.Delete(To(Program)));
            Assert.ThrowsAny<IOException>(() => File.Move(To(Library), To("moved.dll")));
        }

        File.Delete(To(Program));
    }

    // The process of the C# compiler holds its copies as long as it runs.
    [Fact]
    public void AnAssemblyCanBeLoadedWhileItIsHeld()
    {
        var assembly = typeof(CheckedCopier).Assembly.Location;
        var parent = Directory.CreateDirectory(Path.Combine(_root, "analyzers")).FullName;
        var folder = Directory.CreateDirectory(Path.Combine(parent, "0123456789abcdef0123456789abcdef")).FullName;
        WeakReference context;
        using (_copier.Copy([new(assembly, "0/Copied.dll")], folder))
        {
            context = LoadAndUnload(parent, Path.Combine(folder, "0", "Copied.dll"));
        }
        // Windows keeps the file in use until the context has been collected.
        for (var count = 0; context.IsAlive && count < 100; count++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.False(context.IsAlive);
    }

    // Nothing in the caller's frame may refer to the assembly.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference LoadAndUnload(string parent, string path)
    {
        var context = new System.Runtime.Loader.AssemblyLoadContext("copied", isCollectible: true);

        Assert.Equal(typeof(CheckedCopier).Assembly.GetName().Name, context.LoadFromAssemblyPath(path).GetName().Name);

        if (OperatingSystem.IsWindows())
        {
            new UnusedCopyRemover(TimeProvider.System).Remove(parent, "0/Copied.dll", "none");
            Assert.True(File.Exists(path));
        }
        context.Unload();
        return new(context);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("contents", () => new CheckedCopier(null!));
        Assert.Throws<ArgumentNullException>("files", () => _copier.Copy(null!, Copies));
        Assert.Throws<ArgumentException>("folder", () => _copier.Copy(Files, ""));
    }

    // Nobody has it open. Only Windows would refuse to delete it otherwise.
    private static void AssertIsFree(string path) => new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();

    private string From(string name) => Path.Combine(_root, "from", name);

    private string To(string name) => Path.Combine(Copies, name);

    private sealed class Comparing(Action before) : IFileContentComparer
    {
        public bool Equal(Stream first, Stream second)
        {
            before();
            return true;
        }
    }

    private sealed class Trying(ICheckedCopier copier, Action<Exception> failed) : ICheckedCopier
    {
        public IDisposable? Copy(IReadOnlyList<CopiedFile> files, string folder)
        {
            try
            {
                return copier.Copy(files, folder);
            }
            catch (Exception exception)
            {
                failed(exception);
                throw;
            }
        }
    }
}
