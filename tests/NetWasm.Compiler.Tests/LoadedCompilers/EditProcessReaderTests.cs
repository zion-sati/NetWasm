// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class EditProcessReaderTests : IDisposable, IRunningProcessReader
{
    private static readonly RunningProcess Noted = new(7, new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc), "/sdk/dotnet");
    private readonly string _folder = Directory.CreateTempSubdirectory("nwc-edits-").FullName;
    private RunningProcess? _running = Noted;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    RunningProcess? IRunningProcessReader.Read(int id)
    {
        Assert.Equal(7, id);
        return _running;
    }

    private RunningProcess? Read(string? note)
    {
        if (note is not null) File.WriteAllText(Path.Combine(_folder, EditProcessNames.Note), note);
        return new EditProcessReader(this).Read(_folder);
    }

    private static string Json(RunningProcess process) => JsonSerializer.Serialize(process, LoadedCompilerJsonContext.Default.RunningProcess);

    [Fact]
    public void FindsTheOneThatRuns() => Assert.Equal(Noted, Read(Json(Noted)));

    [Fact]
    public void OneThatEndedIsNone()
    {
        _running = null;

        Assert.Null(Read(Json(Noted)));
    }

    // Its number was given again.
    [Fact]
    public void AnotherProgramIsNone()
    {
        _running = Noted with { Program = "/bin/sh" };

        Assert.Null(Read(Json(Noted)));
    }

    [Fact]
    public void WithoutAReadableNoteThereIsNone()
    {
        Assert.Null(Read(null));
        Assert.Null(Read("{"));
        Assert.Null(Read("null"));
        Assert.Null(Read(Json(Noted) + new string(' ', 64 << 10)));
        Assert.Throws<ArgumentException>("folder", () => new EditProcessReader(this).Read(""));
        Assert.Throws<ArgumentNullException>("processes", static () => new EditProcessReader(null!));
    }
}
