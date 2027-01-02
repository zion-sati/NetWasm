// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class RunningProcessTests
{
    private static readonly DateTime Start = new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);
    private static readonly RunningProcess Seen = new(7, Start, "/tools/nwc");
    private readonly IRunningProcessReader _reader = RunningProcesses.Reader;

    // The number alone is given again.
    [Fact]
    public void AProcessIsKnownByItsNumberStartAndProgram()
    {
        Assert.True(Seen.Is(Seen with { Started = Start.AddSeconds(2) }));
        Assert.True(Seen.Is(Seen with { Started = Start.AddSeconds(-2) }));
        Assert.False(Seen.Is(Seen with { Started = Start.AddSeconds(3) }));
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
        var reader = new RunningProcessReader(new Untold(fails), new ProcessStartReader());

        var untold = reader.Read(process.Id)!;

        Assert.Equal(seen with { Program = null }, untold);
        Assert.True(untold.Is(seen));
        Assert.True(seen.Is(untold));
        Assert.False(seen.IsCertainly(untold));
        Assert.False(untold.IsCertainly(seen));
        Assert.False(untold.Is(seen with { Started = seen.Started!.Value.AddMinutes(1) }));
        Assert.False(new ProcessExitWaiter(reader, TimeProvider.System).Wait(seen, TimeSpan.Zero));
        new ProcessEnder(reader).End(seen);
        Assert.False(process.WaitForExit(200));
        process.Kill();
    }

    // macOS tells it only of this user's processes.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AProcessWithoutAStartRunsUnlessItHasEnded(bool runs)
    {
        using var process = Waiting();
        var reader = new RunningProcessReader(new Untold(false), new UntoldStart(runs ? null : process));

        Assert.Equal(runs ? new RunningProcess(process.Id, null, null) : null, reader.Read(process.Id));

        if (runs) process.Kill();
    }

    // Its folder in /proc is gone, or hidden from this user.
    [Fact]
    public void OneWhoseStateLinuxDoesNotTellHasNoProgram()
    {
        using var process = Waiting();
        process.Kill();
        process.WaitForExit();

        Assert.Null(new LinuxProgramPathReader().Read(process));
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
        Assert.InRange(own.Started!.Value, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddSeconds(2));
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
        Assert.True(waiter.Wait(seen with { Started = seen.Started!.Value.AddMinutes(-1) }, TimeSpan.Zero));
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

    // What the system does not tell of a process may be the one that is looked for. It is never taken for it.
    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, false, false)]
    public void WhatIsNotToldMayBeTheSame(bool tellsStart, bool tellsProgram, bool isSame, bool isCertain)
    {
        var told = new RunningProcess(7, tellsStart ? Start : null, tellsProgram ? "/tools/nwc" : null);

        Assert.Equal((true, isSame, isCertain), (told.MayBe(Seen), told.Is(Seen), told.IsCertainly(Seen)));
        Assert.Equal((true, isSame, isCertain), (Seen.MayBe(told), Seen.Is(told), Seen.IsCertainly(told)));
        Assert.False(told.MayBe(Seen with { Id = 8 }));
        Assert.Equal(!tellsStart, told.MayBe(Seen with { Started = Start.AddSeconds(3) }));
        Assert.Equal(!tellsProgram, told.MayBe(Seen with { Program = "/bin/cat" }));
        Assert.Throws<ArgumentNullException>("other", () => told.MayBe(null!));
    }

    // The first process of a Linux machine is the administrator's. In a container it may be this user's.
    [Fact]
    public void AnotherUsersProcessRunsWithoutItsProgram()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux tells whose a process is in a file.");
        Assert.SkipWhen(Environment.IsPrivilegedProcess || User("1") == User("self"), "The first process is this user's.");

        var first = _reader.Read(1)!;

        Assert.Null(first.Program);
        using (var process = Process.GetProcessById(1)) Assert.Null(new ModuleProgramPathReader().Read(process));
        Assert.NotNull(first.Started);
        // Its number was another process's before the machine was started again.
        Assert.False(first.MayBe(first with { Started = first.Started.Value.AddMinutes(-1), Program = "/tools/nwc" }));
        Assert.False(RunningProcesses.Exits.Wait(first with { Program = "/tools/nwc" }, TimeSpan.Zero));

        static string User(string process) => File.ReadLines($"/proc/{process}/status").First(static line => line.StartsWith("Uid:", StringComparison.Ordinal));
    }

    // One that has ended stays until its parent asks about it, as a shell does and sleep never does: the child ends once the
    // shell has become sleep.
    [Fact]
    public void OneWhoseParentHasNotAskedYetHasEnded()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Its state is read there.");
        using var parent = Process.Start(new ProcessStartInfo("/bin/sh", ["-c",
            "(until read name < /proc/$$/comm && [ \"$name\" = sleep ]; do :; done) & echo $!; exec sleep 60"])
        { RedirectStandardOutput = true })!;
        try
        {
            var child = int.Parse(parent.StandardOutput.ReadLine()!, CultureInfo.InvariantCulture);
            Assert.True(SpinWait.SpinUntil(() => _reader.Read(child) is null, TimeSpan.FromSeconds(30)));
            Assert.Contains(") Z ", File.ReadAllText($"/proc/{child}/stat"), StringComparison.Ordinal);
        }
        finally
        {
            parent.Kill();
        }
    }

    // Such as one with administrator rights. Which processes a machine refuses depends on the rights of the tests there.
    [Fact]
    public void OneThatWindowsRefusesToOpenRuns()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a process is not opened.");
        // For the analyzer.
        if (!OperatingSystem.IsWindows()) return;

        Assert.Equal(new RunningProcess(7, null, null), new WindowsRunningProcessReader(new Refusing(1)).Read(7));
        Assert.Null(new WindowsRunningProcessReader(new Refusing(0)).Read(7));
        Assert.False(new ProcessHandleExitWaiter(new Refusing(int.MaxValue), TimeProvider.System).Wait(Seen, TimeSpan.FromMilliseconds(120)));
        // It ends while it is looked for.
        Assert.True(new ProcessHandleExitWaiter(new Refusing(2), TimeProvider.System).Wait(Seen, TimeSpan.FromSeconds(30)));
        NeedTheirInputs();
    }

    // As one that is ending may be. It runs until its files are closed.
    [Fact]
    public void OneThatTellsNeitherItsTimeNorItsProgramRuns()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a process is not opened.");
        // For the analyzer.
        if (!OperatingSystem.IsWindows()) return;

        Assert.Equal(new RunningProcess(Environment.ProcessId, null, null), new WindowsRunningProcessReader(new OpenedToWaitOnly()).Read(Environment.ProcessId));
    }

    [SupportedOSPlatform("windows")]
    private static void NeedTheirInputs()
    {
        Assert.Throws<ArgumentNullException>("opener", () => new WindowsRunningProcessReader(null!));
        Assert.Throws<ArgumentNullException>("opener", () => new ProcessHandleExitWaiter(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new ProcessHandleExitWaiter(new Refusing(0), null!));
    }

    [Fact]
    public void WindowsRefusesNoProcessThatIsNotThere()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere a process is not opened.");
        // For the analyzer.
        if (!OperatingSystem.IsWindows()) return;
        // Numbers there are multiples of four.
        using var none = new WindowsProcessOpener().Open(int.MaxValue, out var refused);
        using var own = new WindowsProcessOpener().Open(Environment.ProcessId, out var ownRefused);

        Assert.Equal((true, false), (none.IsInvalid, refused));
        Assert.Equal((false, false), (own.IsInvalid, ownRefused));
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
        var folder = WorkingFolders.NameOf(Directory.CreateTempSubdirectory("netwasm-deleted-").FullName);
        var copy = Path.Combine(folder, "cat");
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
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("processes", () => new ProcessExitWaiter(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new ProcessExitWaiter(_reader, null!));
        Assert.Throws<ArgumentNullException>("processes", () => new ProcessEnder(null!));
        Assert.Throws<ArgumentNullException>("programs", () => new RunningProcessReader(null!, new ProcessStartReader()));
        Assert.Throws<ArgumentNullException>("starts", () => new RunningProcessReader(new Untold(false), null!));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessStartReader().Read(null!));
        Assert.Throws<ArgumentNullException>("process", () => new LinuxProgramPathReader().Read(null!));
        Assert.Throws<ArgumentNullException>("process", () => new ModuleProgramPathReader().Read(null!));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessExitWaiter(_reader, TimeProvider.System).Wait(null!, default));
        Assert.Throws<ArgumentNullException>("process", () => new ProcessEnder(_reader).End(null!));
    }

    private sealed class Untold(bool fails) : IProgramPathReader
    {
        public string? Read(Process process) => fails ? throw new Win32Exception("no path") : null;
    }

    private sealed class UntoldStart(Process? ends) : IProcessStartReader
    {
        public DateTime Read(Process process)
        {
            ends?.Kill();
            ends?.WaitForExit();
            throw new Win32Exception("no start");
        }
    }

    // Refuses to open the process that often. After that none has its number.
    private sealed class Refusing(int times) : IWindowsProcessOpener
    {
        private int _left = times;

        public SafeProcessHandle Open(int id, out bool refused)
        {
            refused = _left-- > 0;
            return new SafeProcessHandle();
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed class OpenedToWaitOnly : IWindowsProcessOpener
    {
        private const uint Wait = 0x0010_0000;

        public SafeProcessHandle Open(int id, out bool refused)
        {
            refused = false;
            return NativeWindowsProcesses.OpenProcess(Wait, inherits: false, id);
        }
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
