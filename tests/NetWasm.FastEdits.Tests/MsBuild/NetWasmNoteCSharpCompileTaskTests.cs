// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text.Json;
using Microsoft.Build.Utilities;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.MsBuild;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmNoteCSharpCompileTaskTests : IDisposable
{
    private static readonly DateTime Started = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private NetWasmNoteCSharpCompileTask Task(string path, string? digest) => new()
    {
        BuildEngine = new RecordingBuildEngine(),
        NotePath = path,
        Arguments = [new TaskItem("/out:App.dll"), new TaskItem("a%3bb.cs")],
        Started = Started.Ticks.ToString(CultureInfo.InvariantCulture),
        Assembly = _folder.Write("App.dll", "assembly"),
        Digest = digest,
    };

    private CSharpNote Note(string? digest)
    {
        // Of the build before.
        var path = _folder.Write("csharp.json", "longer than the new one ".PadRight(5000));
        // Of a build that was stopped.
        _folder.Write("csharp.json.new", "half");
        var task = Task(path, digest);
        Assert.True(task.Execute());
        Assert.Equal("", task.Failure);
        Assert.False(File.Exists(path + ".new"));
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        return JsonSerializer.Deserialize(File.ReadAllBytes(path), SessionNoteJsonContext.Default.CSharpNote)!;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void HasTheArgumentsAndTheAssemblyAsItIs(string? digest)
    {
        var note = Note(digest);

        Assert.Equal(["/out:App.dll", "a;b.cs"], note.Arguments);
        // Of "assembly".
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("assembly"u8)), note.Output);
        Assert.Equal((Started, DateTimeKind.Utc), (note.Started, note.Started.Kind));
    }

    // The build goes on, and must not leave the note of the assembly before this one.
    [Fact]
    public void WithoutTheAssemblyThereIsNoNote()
    {
        var path = _folder.Write("csharp.json", "of the build before");
        var task = Task(path, digest: null);
        File.Delete(task.Assembly);

        Assert.True(task.Execute());

        Assert.Contains("App.dll", task.Failure, StringComparison.Ordinal);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void AFolderWithoutTheRightToWriteCostsOnlyTheEdits()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "This user may write everywhere.");
        var path = _folder.Write("edits/csharp.json", "of the build before");
        var task = Task(path, digest: null);
        using var _ = new ReadOnlyFolder(Path.GetDirectoryName(path)!);

        Assert.True(task.Execute());

        Assert.Contains(path, task.Failure, StringComparison.Ordinal);
    }

    // Avalonia's step runs before the C# compiler's step has ended. MSBuild writes the digest in upper case.
    [Fact]
    public void ADigestFromBeforeAnotherStepCounts() => Assert.Equal("fecd04", Note("FECD04").Output);
}
