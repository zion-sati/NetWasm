// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.ComponentModel;
using System.Diagnostics;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class RunningProcessTests
{
    private static readonly RunningProcess Seen = new(7, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc), "/tools/nwc");
    private readonly RunningProcessReader _reader = new();

    // The number alone is given again.
    [Fact]
    public void AProcessIsKnownByItsNumberStartAndProgram()
    {
        Assert.True(Seen.Is(Seen with { Started = Seen.Started.AddSeconds(2) }));
        Assert.True(Seen.Is(Seen with { Started = Seen.Started.AddSeconds(-2) }));
        Assert.False(Seen.Is(Seen with { Started = Seen.Started.AddSeconds(3) }));
        Assert.False(Seen.Is(Seen with { Id = 8 }));
        Assert.False(Seen.Is(Seen with { Program = "/tools/other" }));
        Assert.Throws<ArgumentNullException>("other", () => Seen.Is(null!));
    }

    [Fact]
    public void ReadsThisProcess()
    {
        var own = _reader.Read(Environment.ProcessId)!;

        Assert.Equal((Environment.ProcessId, Environment.ProcessPath), (own.Id, own.Program));
        Assert.InRange(own.Started, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddSeconds(2));
        Assert.True(own.Is(_reader.Read(Environment.ProcessId)!));
    }

    [Fact]
    public void AProcessThatEndedIsNone()
    {
        using var process = Sleeping();
        var seen = _reader.Read(process.Id)!;
        var waiter = new ProcessExitWaiter(_reader, TimeProvider.System);

        Assert.False(waiter.Wait(seen, TimeSpan.FromMilliseconds(50)));
        new ProcessEnder(_reader).End(seen);

        Assert.True(waiter.Wait(seen, TimeSpan.FromSeconds(30)));
        process.WaitForExit();
        Assert.Null(_reader.Read(process.Id));
        new ProcessEnder(_reader).End(seen);
    }

    // Windows, where one that is ending can't be read any more, waits on the process itself.
    [Fact]
    public void WaitsOnTheProcessItself()
    {
        using var process = Sleeping();
        var seen = _reader.Read(process.Id)!;
        var waiter = new ProcessHandleExitWaiter();

        Assert.False(waiter.Wait(seen, TimeSpan.FromMilliseconds(50)));
        // The time for it may be over before it is asked.
        Assert.False(waiter.Wait(seen, TimeSpan.FromSeconds(-1)));
        // The number is given again.
        Assert.True(waiter.Wait(seen with { Started = seen.Started.AddMinutes(-1) }, TimeSpan.Zero));
        process.Kill();

        Assert.True(waiter.Wait(seen, TimeSpan.FromSeconds(30)));
        process.WaitForExit();
        Assert.True(waiter.Wait(seen, TimeSpan.Zero));
        Assert.Throws<ArgumentNullException>("process", () => waiter.Wait(null!, TimeSpan.Zero));
    }

    // A build that ended one writes the same files next. Only Windows keeps them from it.
    [Fact]
    public void NothingOfAProcessIsInUseOnceItIsWaitedFor()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a file in use can be deleted.");
        for (var run = 0; run < 20; run++)
        {
            var folder = Directory.CreateTempSubdirectory("netwasm-ended-").FullName;
            var program = Path.Combine(folder, "ping.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), program);
            using var process = Process.Start(new ProcessStartInfo(program, "-n 60 127.0.0.1") { CreateNoWindow = true, WorkingDirectory = folder })!;
            var seen = _reader.Read(process.Id)!;

            new ProcessEnder(_reader).End(seen);

            Assert.True(new ProcessHandleExitWaiter().Wait(seen, TimeSpan.FromSeconds(30)));
            File.Delete(program);
            Directory.Delete(folder);
        }
    }

    // Nobody ends what it cannot look at.
    [Fact]
    public void AProcessThatCannotBeReadIsNotEnded()
    {
        using var process = Sleeping();

        new ProcessEnder(new Unreadable()).End(Seen with { Id = process.Id });

        Assert.False(process.WaitForExit(200));
        process.Kill();
    }

    [Fact]
    public void AKernelThreadHasNoProgram()
    {
        // The second process of a Linux machine is one. In a container the number is nobody's.
        if (OperatingSystem.IsLinux()) Assert.Null(_reader.Read(2));
    }

    // The first process of a Linux machine is the administrator's. In a container it may be this user's.
    [Fact]
    public void AnotherUsersProcessIsNone()
    {
        if (!OperatingSystem.IsLinux() || Environment.IsPrivilegedProcess || User("1") == User("self")) return;

        Assert.Null(_reader.Read(1));

        static string User(string process) => File.ReadLines($"/proc/{process}/status").First(static line => line.StartsWith("Uid:", StringComparison.Ordinal));
    }

    // What has the number now is somebody else's.
    [Fact]
    public void AnotherProcessIsNotEnded()
    {
        using var process = Sleeping();
        var other = _reader.Read(process.Id)! with { Program = "/tools/nwc" };

        new ProcessEnder(_reader).End(other);

        Assert.True(new ProcessExitWaiter(_reader, TimeProvider.System).Wait(other, TimeSpan.Zero));
        Assert.False(process.WaitForExit(200));
        process.Kill();
    }

    // Its program can be replaced while it runs, as an update of the package does.
    [Fact]
    public void AProgramThatWasDeletedKeepsItsPath()
    {
        // Linux marks the path of a deleted program, and the others do not.
        if (!OperatingSystem.IsLinux()) return;
        // One program may be all the system's tools, and go by the name it is started with.
        var folder = Directory.CreateTempSubdirectory("netwasm-deleted-");
        var copy = Path.Combine(folder.FullName, "sleep");
        File.Copy("/bin/sleep", copy);
        File.SetUnixFileMode(copy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var process = Process.Start(copy, "60");
        try
        {
            File.Delete(copy);

            Assert.Equal(copy, _reader.Read(process.Id)!.Program);
        }
        finally
        {
            process.Kill();
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("processes", () => new ProcessExitWaiter(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new ProcessExitWaiter(_reader, null!));
        Assert.Throws<ArgumentNullException>("processes", () => new ProcessEnder(null!));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessExitWaiter(_reader, TimeProvider.System).Wait(null!, default));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessEnder(_reader).End(null!));
    }

    private sealed class Unreadable : IRunningProcessReader
    {
        public RunningProcess? Read(int id) => null;
    }

    private static Process Sleeping() => OperatingSystem.IsWindows()
        ? Process.Start(new ProcessStartInfo("ping", "-n 60 127.0.0.1") { CreateNoWindow = true })!
        : Process.Start("sleep", "60");
}
