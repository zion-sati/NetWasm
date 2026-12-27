// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.ComponentModel;
using System.Diagnostics;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class RunningProcessTests
{
    private static readonly RunningProcess Seen = new(7, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc), "/tools/nwc");
    private readonly IRunningProcessReader _reader = RunningProcesses.Reader;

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
        Assert.True(Seen.IsCertainly(Seen));
        Assert.False(Seen.IsCertainly(Seen with { Program = "/tools/other" }));
    }

    // macOS may not tell where a deleted program was. The process still runs, but nobody ends it on a guess.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AProcessWithoutAPathStillRuns(bool fails)
    {
        using var process = Waiting();
        var seen = _reader.Read(process.Id)!;
        var reader = new RunningProcessReader(new Untold(fails));

        var untold = reader.Read(process.Id)!;

        Assert.Equal(seen with { Program = null }, untold);
        Assert.True(untold.Is(seen));
        Assert.True(seen.Is(untold));
        Assert.False(seen.IsCertainly(untold));
        Assert.False(untold.IsCertainly(seen));
        Assert.False(untold.Is(seen with { Started = seen.Started.AddMinutes(1) }));
        Assert.False(new ProcessExitWaiter(reader, TimeProvider.System).Wait(seen, TimeSpan.Zero));
        new ProcessEnder(reader).End(seen);
        Assert.False(process.WaitForExit(200));
        process.Kill();
    }

    // How macOS is asked.
    [Fact]
    public void AProcessKnowsItsMainModule()
    {
        using var own = Process.GetCurrentProcess();

        Assert.Equal(Environment.ProcessPath, new ModuleProgramPathReader().Read(own), ignoreCase: OperatingSystem.IsWindows());
    }

    [Fact]
    public void ReadsThisProcess()
    {
        var own = _reader.Read(Environment.ProcessId)!;

        Assert.Equal(Environment.ProcessId, own.Id);
        // Windows gives the path as the disk has it, and not as the program was started.
        Assert.Equal(Environment.ProcessPath, own.Program, ignoreCase: OperatingSystem.IsWindows());
        Assert.InRange(own.Started, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddSeconds(2));
        Assert.True(own.Is(_reader.Read(Environment.ProcessId)!));
    }

    [Fact]
    public void AProcessThatEndedIsNone()
    {
        using var process = Waiting();
        var seen = _reader.Read(process.Id)!;
        var waiter = new ProcessExitWaiter(_reader, TimeProvider.System);

        Assert.False(waiter.Wait(seen, TimeSpan.FromMilliseconds(50)));
        new ProcessEnder(_reader).End(seen);

        Assert.True(waiter.Wait(seen, TimeSpan.FromSeconds(30)));
        process.WaitForExit();
        Assert.Null(_reader.Read(process.Id));
        new ProcessEnder(_reader).End(seen);
    }

    // Each system's own way.
    [Fact]
    public void WaitsForTheEndOfAProcess()
    {
        using var process = Waiting();
        var seen = _reader.Read(process.Id)!;
        var waiter = RunningProcesses.Exits;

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

    // A build that ended one writes the project's files next. Only Windows keeps it from those that are in use, as the folder is
    // that a process works in. Nothing is said about the program's own file.
    [Fact]
    public void NothingOfAProcessIsInUseOnceItIsWaitedFor()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a file in use can be deleted.");
        for (var run = 0; run < 20; run++)
        {
            var folder = Directory.CreateTempSubdirectory("netwasm-ended-").FullName;
            using var process = Process.Start(new ProcessStartInfo("ping", "-n 60 127.0.0.1") { CreateNoWindow = true, WorkingDirectory = folder })!;
            var seen = _reader.Read(process.Id)!;

            new ProcessEnder(_reader).End(seen);

            Assert.True(RunningProcesses.Exits.Wait(seen, TimeSpan.FromSeconds(30)));
            Directory.Delete(folder);
        }
    }

    // Nobody ends what it cannot look at.
    [Fact]
    public void AProcessThatCannotBeReadIsNotEnded()
    {
        using var process = Waiting();

        new ProcessEnder(new Unreadable()).End(Seen with { Id = process.Id });

        Assert.False(process.WaitForExit(200));
        process.Kill();
    }

    [Fact]
    public void AKernelThreadHasNoProgram()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux shows parts of its kernel as processes.");
        // The second process is one. In a container the number is nobody's.
        Assert.Null(_reader.Read(2));
    }

    // The first process of a Linux machine is the administrator's. In a container it may be this user's.
    [Fact]
    public void AnotherUsersProcessIsNone()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux tells whose a process is in a file.");
        Assert.SkipWhen(Environment.IsPrivilegedProcess || User("1") == User("self"), "The first process is this user's.");

        Assert.Null(_reader.Read(1));

        static string User(string process) => File.ReadLines($"/proc/{process}/status").First(static line => line.StartsWith("Uid:", StringComparison.Ordinal));
    }

    // What has the number now is somebody else's.
    [Fact]
    public void AnotherProcessIsNotEnded()
    {
        using var process = Waiting();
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
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The file of a program that runs can't be deleted there.");
        // For the analyzer.
        if (OperatingSystem.IsWindows()) return;
        // One program may be all the system's tools, and go by the name it is started with.
        var folder = Directory.CreateTempSubdirectory("netwasm-deleted-");
        var copy = Path.Combine(folder.FullName, "cat");
        File.Copy("/bin/cat", copy);
        File.SetUnixFileMode(copy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var process = Echoing(copy);
        try
        {
            var seen = _reader.Read(process.Id)!;
            File.Delete(copy);

            var running = _reader.Read(process.Id)!;
            Assert.True(running.Is(seen));
            // Linux marks the path of a deleted program. macOS may tell none.
            if (OperatingSystem.IsLinux() || running.Program is not null) Assert.Equal(seen.Program, running.Program);
            if (OperatingSystem.IsLinux()) Assert.Equal(copy, running.Program);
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
        Assert.Throws<ArgumentNullException>("programs", () => new RunningProcessReader(null!));
        Assert.Throws<ArgumentNullException>("process", () => new LinuxProgramPathReader().Read(null!));
        Assert.Throws<ArgumentNullException>("process", () => new ModuleProgramPathReader().Read(null!));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessExitWaiter(_reader, TimeProvider.System).Wait(null!, default));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessEnder(_reader).End(null!));
    }

    private sealed class Untold(bool fails) : IProgramPathReader
    {
        public string? Read(Process process) => fails ? throw new Win32Exception("no path") : null;
    }

    private sealed class Unreadable : IRunningProcessReader
    {
        public RunningProcess? Read(int id) => null;
    }

    private static Process Waiting() => OperatingSystem.IsWindows()
        ? Process.Start(new ProcessStartInfo("ping", "-n 60 127.0.0.1") { CreateNoWindow = true })!
        : Echoing("cat");

    // On Linux a process that was just started has its parent's program for a moment. Once it answers, it has its own.
    private static Process Echoing(string program)
    {
        var process = Process.Start(new ProcessStartInfo(program) { RedirectStandardInput = true, RedirectStandardOutput = true })!;
        process.StandardInput.WriteLine("runs");
        process.StandardInput.Flush();
        Assert.Equal("runs", process.StandardOutput.ReadLine());
        return process;
    }
}
