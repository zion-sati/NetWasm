// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Build.Utilities;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.MsBuild;
using Xunit;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmNoteInputsTaskTests : IDisposable
{
    private static readonly DateTime Old = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string Save(string name, DateTime written)
    {
        var path = _folder.Write(name, "text");
        File.SetLastWriteTimeUtc(path, written);
        return path;
    }

    private NetWasmNoteInputsTask Task(string identity, bool isFirst) => new()
    {
        BuildEngine = new RecordingBuildEngine(),
        NotePath = Path.Combine(_folder.Root, "edits", "inputs.json"),
        Identity = identity,
        IsFirst = isFirst,
        ProjectDirectory = _folder.Root,
        OwnFolder = "obj/",
        Projects = [new TaskItem("App.csproj")],
        Evaluated = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),
        Files = [new TaskItem("Main.axaml"), new TaskItem("later.dll")],
    };

    private InputsNote Note(string identity, bool isFirst = true)
    {
        Directory.CreateDirectory(Path.Combine(_folder.Root, "edits"));
        var task = Task(identity, isFirst);
        Assert.True(task.Execute());
        Assert.Equal("", task.Failure);
        Assert.False(File.Exists(task.NotePath + ".new"));
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(task.NotePath));
        return JsonSerializer.Deserialize(File.ReadAllBytes(task.NotePath), SessionNoteJsonContext.Default.InputsNote)!;
    }

    // The files that change between the two times a build does so.
    [Fact]
    public void KeepsWhatThisBuildHasNoted()
    {
        var (project, page, later) = (Save("App.csproj", Old), Save("Main.axaml", Old), Path.Combine(_folder.Root, "later.dll"));
        var before = DateTime.UtcNow;

        var first = Note("one");

        Assert.Equal(("one", Path.Combine(_folder.Root, "obj/")), (first.Build, first.OwnFolder));
        Assert.InRange(first.Started, before, DateTime.UtcNow);
        Assert.Equal([project, page], first.Files.Keys.Order());
        Save("Main.axaml", Old.AddDays(1));
        Save("later.dll", Old);

        var second = Note("one", isFirst: false);

        Assert.Equal(first.Started, second.Started);
        Assert.Equal((new(4, Old), new(4, Old)), (second.Files[page].State, second.Files[later].State));

        // The next build reads the file as it is by then.
        Assert.Equal(new FileState(4, Old.AddDays(1)), Note("two").Files[page].State);
    }

    // A build that was killed, or a full disk, leaves such a file. The next build is one like any other.
    [Theory]
    [InlineData("")]
    [InlineData("{\"Build\":\"before\",\"Sta")]
    [InlineData("null")]
    public void WhatAnEarlierBuildLeftDoesNotMatter(string left)
    {
        Save("Main.axaml", Old);
        _folder.Write("edits/inputs.json", left);
        _folder.Write("edits/inputs.json.new", left);

        Assert.Equal(["Main.axaml"], Note("one").Files.Keys.Select(Path.GetFileName));
    }

    [Fact]
    public void ANoteThatCannotBeReadDoesNotMatterEither()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "This user may read every file.");
        var path = _folder.Write("edits/inputs.json", "{}");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.None);

        Assert.Equal("one", Note("one").Build);
    }

    // What was noted before the build read it is lost, and a file may have changed since. So a new note would be wrong.
    [Theory]
    [InlineData(null, "inputs.json")]
    [InlineData("{\"Build\":\"one\",\"Sta", "inputs.json is damaged: ")]
    [InlineData("null", "inputs.json is damaged: ")]
    [InlineData("{\"Build\":\"two\",\"Started\":\"2026-01-02T03:04:05Z\",\"OwnFolder\":\"obj\",\"Files\":{}}", "is of another build.")]
    public void WithoutItsOwnNoteTheBuildAddsNothing(string? left, string failure)
    {
        Directory.CreateDirectory(Path.Combine(_folder.Root, "edits"));
        if (left is not null) _folder.Write("edits/inputs.json", left);
        var task = Task("one", isFirst: false);

        Assert.True(task.Execute());

        Assert.Contains(failure, task.Failure, StringComparison.Ordinal);
        Assert.Equal(left, File.Exists(task.NotePath) ? File.ReadAllText(task.NotePath) : null);
    }

    [Fact]
    public void AFolderWithoutTheRightToWriteCostsOnlyTheEdits()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "This user may write everywhere.");
        var task = Task("one", isFirst: true);
        using var _ = new ReadOnlyFolder(Path.GetDirectoryName(_folder.Write("edits/inputs.json", "{}"))!);

        Assert.True(task.Execute());

        Assert.Contains(task.NotePath, task.Failure, StringComparison.Ordinal);
    }

    // It may have been saved between MSBuild's look at it and this.
    [Fact]
    public void AProjectThatWasJustSavedIsNotKnown()
    {
        var project = _folder.Write("App.csproj", "text");

        Assert.Equal(FileState.Unknown, Note("one").Files[project].State);
    }

    [Fact]
    public void NeedsItsServices()
    {
        Assert.Throws<ArgumentNullException>("inputs", () => new NetWasmNoteInputsTask(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new NetWasmNoteInputsTask(new InputNoter(new FileStateReader(), new FileDigester(), TimeProvider.System), null!));
    }
}
