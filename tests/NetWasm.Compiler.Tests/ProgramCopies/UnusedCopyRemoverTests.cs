// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.ProgramCopies;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ProgramCopies;

public sealed class UnusedCopyRemoverTests : IDisposable
{
    private const string Program = "nwc.exe";
    private const string Current = "00000000000000000000000000000000", Old = "11111111111111111111111111111111", Other = "22222222222222222222222222222222";
    private readonly UnusedCopyRemover _remover = new(TimeProvider.System);
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-unused-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void RemovesEveryOtherCopy()
    {
        foreach (var name in (string[])[Current, Old, Other]) Make(name, Program, "de/Texts.dll");

        Remove();

        Assert.Equal([Current], Names());
        Assert.True(File.Exists(Path.Combine(_root, Current, Program)));
    }

    // Whatever else is there is not ours.
    [Fact]
    public void LeavesWhatHasNoNameOfACopy()
    {
        Make("tools", Program);
        Make(Old + "0", Program);
        File.WriteAllText(Path.Combine(_root, Other), "");

        Remove();

        Assert.Equal([Old + "0", "tools"], Names());
        Assert.True(File.Exists(Path.Combine(_root, Other)));
    }

    [Fact]
    public void FollowsNoLink()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !Environment.IsPrivilegedProcess, "Only an administrator can make one there.");
        var elsewhere = Directory.CreateTempSubdirectory("netwasm-elsewhere-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(elsewhere, Program), "");
            Directory.CreateSymbolicLink(Path.Combine(_root, Old), elsewhere);
            Make(Other, Program);
            Directory.CreateSymbolicLink(Path.Combine(_root, Other, "de"), elsewhere);

            Remove();

            Assert.Equal([Old], Names());
            Assert.True(File.Exists(Path.Combine(elsewhere, Program)));
        }
        finally
        {
            Directory.Delete(elsewhere, recursive: true);
        }
    }

    // Somebody has just made it and is about to put the program there.
    [Fact]
    public void AFolderWithoutAProgramStaysForADay()
    {
        Make(Old, "Library.dll");
        Make(Other, "Library.dll");
        Directory.SetLastWriteTimeUtc(Path.Combine(_root, Other), DateTime.UtcNow.AddHours(-25));

        Remove();

        Assert.Equal([Old], Names());
    }

    [Fact]
    public void ACopyThatRunsStays()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere the file of a program that runs can be deleted.");
        Make(Old, "Library.dll");
        var program = Path.Combine(_root, Old, Program);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), program);
        using var process = Process.Start(new ProcessStartInfo(program, "-n 60 127.0.0.1") { CreateNoWindow = true })!;
        var seen = RunningProcesses.Reader.Read(process.Id)!;

        Remove();
        Assert.Equal([Program, "Library.dll"], Directory.GetFiles(Path.Combine(_root, Old)).Select(Path.GetFileName).OrderDescending(StringComparer.Ordinal));

        new ProcessEnder(RunningProcesses.Reader).End(seen);
        Assert.True(RunningProcesses.Exits.Wait(seen, TimeSpan.FromSeconds(30)));
        // The wait is for what the process had open. The system, or what scans programs, may have its file for a moment longer.
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Remove();
            return !Names().Any();
        }, TimeSpan.FromSeconds(30)));
    }

    // On Windows it is in use.
    [Fact]
    public void ACopyThatCannotBeRemovedKeepsNoOther()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Needs a folder that this user may not change.");
        Make(Old, Program);
        Make(Other, Program);
        SetMode(Path.Combine(_root, Old), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            Remove();
        }
        finally
        {
            SetMode(Path.Combine(_root, Old), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.Equal([Old], Names());
    }

    [Fact]
    public void WithoutAnExceptionAllGo()
    {
        Make(Current, Program);
        Make(Old, Program);

        _remover.Remove(_root, Program, except: null);

        Assert.Empty(Names());
    }

    [Fact]
    public void WhereThereIsNoFolderNothingIsRemoved()
    {
        _remover.Remove(Path.Combine(_root, "absent"), Program, Current);

        Assert.Empty(Names());
    }

    [Fact]
    public void AFolderThatCannotBeReadStaysAsItIs()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Needs a folder that this user may not read.");
        Make(Old, Program);
        SetMode(_root, UnixFileMode.None);
        try
        {
            Remove();
        }
        finally
        {
            SetMode(_root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.Equal([Old], Names());
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("clock", () => new UnusedCopyRemover(null!));
        Assert.Throws<ArgumentException>("parent", () => _remover.Remove("", Program, Current));
        Assert.Throws<ArgumentException>("first", () => _remover.Remove(_root, "", Current));
        Assert.Throws<ArgumentOutOfRangeException>("except", () => _remover.Remove(_root, Program, ""));
    }

    private static void SetMode(string folder, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, mode);
    }

    private void Remove() => _remover.Remove(_root, Program, Current);

    private void Make(string folder, params string[] files)
    {
        foreach (var file in files)
        {
            var path = Path.Combine(_root, folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }
    }

    private IEnumerable<string?> Names() => Directory.GetDirectories(_root).Select(Path.GetFileName).Order(StringComparer.Ordinal);
}
