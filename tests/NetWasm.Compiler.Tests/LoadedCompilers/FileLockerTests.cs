// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.Versioning;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class FileLockerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("netwasm-lock-").FullName;
    private readonly FileLocker _locker = new(new FileLockFactory(), TimeProvider.System);

    private string Path => System.IO.Path.Combine(_folder, "lock");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void OnlyOneHasIt()
    {
        using (var first = _locker.Lock(Path, TimeSpan.Zero)!)
        {
            Assert.True(first.Holds());
            Assert.Null(_locker.Lock(Path, TimeSpan.Zero));
            Assert.Null(_locker.Lock(Path, TimeSpan.FromMilliseconds(50)));
            Assert.True(first.Holds());
        }

        using var next = _locker.Lock(Path, TimeSpan.Zero);
        Assert.NotNull(next);
    }

    [Fact]
    public async Task TheNextWaitsForIt()
    {
        var first = _locker.Lock(Path, TimeSpan.Zero)!;
        var next = Task.Run(() => _locker.Lock(Path, TimeSpan.FromMinutes(1)), TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(next.IsCompleted);

        first.Dispose();

        using var taken = await next;
        Assert.NotNull(taken);
    }

    [Fact]
    public void NotOfAFileThatIsGone()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Nobody can delete a file there that is open like this.");
        using var first = _locker.Lock(Path, TimeSpan.Zero)!;
        File.Delete(Path);
        Assert.False(first.Holds());

        using var second = _locker.Lock(Path, TimeSpan.Zero)!;

        Assert.False(first.Holds());
        Assert.True(second.Holds());
    }

    // Some network folders lock nothing and say nothing. .NET can be told to do the same, for a whole process.
    [Fact]
    public async Task WhereNothingIsLockedOnlyTheNewerOneHasIt()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), ".NET has no such switch there, and its files are always locked.");
        const string Unlocked = "DOTNET_SYSTEM_IO_DISABLEFILELOCKING";
        if (Environment.GetEnvironmentVariable(Unlocked) != "1")
        {
            var self = new ProcessStartInfo("dotnet", [typeof(FileLockerTests).Assembly.Location, "-method", $"{typeof(FileLockerTests).FullName}.{nameof(WhereNothingIsLockedOnlyTheNewerOneHasIt)}"])
            {
                Environment = { [Unlocked] = "1" },
                RedirectStandardOutput = true,
            };
            using var process = Process.Start(self)!;
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(process.ExitCode == 0 && output.Contains("Total: 1,", StringComparison.Ordinal), output);
            return;
        }

        using (var first = _locker.Lock(Path, TimeSpan.Zero)!)
        using (var second = _locker.Lock(Path, TimeSpan.Zero)!)
        {
            Assert.False(first.Holds());
            Assert.True(second.Holds());
        }

        // Also if both come at the same moment.
        var factory = new FileLockFactory();
        for (var i = 0; i < 2000; i++)
        {
            var taken = new IFileLock[2];
            using var together = new Barrier(2);
            Parallel.For(0, 2, n =>
            {
                together.SignalAndWait(TestContext.Current.CancellationToken);
                taken[n] = factory.Create(Path)!;
            });
            Assert.Single(taken, static one => one.Holds());
            foreach (var one in taken) one.Dispose();
        }
    }

    // FAT knows only every other second.
    [Theory]
    [InlineData(1.9, true)]
    [InlineData(-1.9, true)]
    [InlineData(2.1, false)]
    [InlineData(-2.1, false)]
    public void AFileSystemMayRoundItsTime(double seconds, bool holds)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A locked file cannot be opened there, not even to give it a time.");
        using var taken = _locker.Lock(Path, TimeSpan.Zero)!;

        File.SetLastWriteTimeUtc(Path, File.GetLastWriteTimeUtc(Path).AddSeconds(seconds));

        Assert.Equal(holds, taken.Holds());
    }

    [Fact]
    public void TriesAgainWhenTheFileIsGoneAsSoonAsItIsLocked()
    {
        var (gone, there) = (new Taken(false), new Taken(true));
        var locker = new FileLocker(new Factory(gone, there), TimeProvider.System);

        Assert.Same(there, locker.Lock(Path, TimeSpan.FromMinutes(1)));

        Assert.True(gone.IsDisposed);
        Assert.False(there.IsDisposed);
    }

    // It opens, and only its owner may change its time.
    [Fact]
    public void AFileThatCannotBeMarkedIsClosed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "This user may change the time of every file that opens.");

        for (var i = 0; i < 2; i++) Assert.Throws<UnauthorizedAccessException>(() => new FileLockFactory().Create("/dev/null"));
    }

    private sealed class Factory(params IFileLock[] locks) : IFileLockFactory
    {
        private int _next;

        public IFileLock? Create(string path) => locks[_next++];
    }

    private sealed class Taken(bool holds) : IFileLock
    {
        public bool IsDisposed { get; private set; }

        public bool Holds() => holds;

        public void Dispose() => IsDisposed = true;
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void NobodyElseReadsTheFile()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A file has no such mode there.");
        using var taken = _locker.Lock(Path, TimeSpan.Zero);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path));
    }

    // Another user's file stays that. Windows also refuses one that is just being deleted, so it is tried again there.
    [Fact]
    public void ARefusedFileIsWaitedForOnWindowsOnly()
    {
        File.WriteAllText(Path, "");
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(Path, FileAttributes.ReadOnly);
            Assert.Null(_locker.Lock(Path, TimeSpan.Zero));
            using var letGo = new Timer(_ => File.SetAttributes(Path, FileAttributes.Normal), null, TimeSpan.FromMilliseconds(100), Timeout.InfiniteTimeSpan);
            using var taken = _locker.Lock(Path, TimeSpan.FromMinutes(1));
            Assert.NotNull(taken);
            return;
        }
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "Needs a user who may not do everything.");
        File.SetUnixFileMode(Path, UnixFileMode.UserRead);
        var watch = Stopwatch.StartNew();

        Assert.Throws<UnauthorizedAccessException>(() => _locker.Lock(Path, TimeSpan.FromMinutes(5)));

        Assert.True(watch.Elapsed < TimeSpan.FromMinutes(4));
    }

    // Windows says so while another process deletes the file. Elsewhere it stays that way.
    [Fact]
    public void AFileThatMayNotBeOpenedIsNobodysOnWindowsOnly()
    {
        var factory = new FileLockFactory();
        if (OperatingSystem.IsWindows()) Assert.Null(factory.Create(_folder));
        else Assert.Throws<UnauthorizedAccessException>(() => factory.Create(_folder));
    }

    // Nobody has a lock that cannot be made, so waiting would not help.
    [Fact]
    public void ItsFolderMustBeThere()
    {
        var watch = Stopwatch.StartNew();

        Assert.Throws<DirectoryNotFoundException>(() => _locker.Lock(System.IO.Path.Combine(_folder, "none", "lock"), TimeSpan.FromMinutes(5)));

        Assert.True(watch.Elapsed < TimeSpan.FromMinutes(4));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("locks", () => new FileLocker(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new FileLocker(new FileLockFactory(), null!));
        Assert.Throws<ArgumentException>("path", () => new FileLockFactory().Create(""));
        Assert.Throws<ArgumentException>("path", () => _locker.Lock("", TimeSpan.Zero));
        Assert.Throws<ArgumentNullException>("path", () => new FileLock(null!, null!, default));
        Assert.Throws<ArgumentNullException>("file", () => new FileLock(Path, null!, default));
    }
}
