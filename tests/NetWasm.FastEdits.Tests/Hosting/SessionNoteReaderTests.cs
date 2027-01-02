// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Hosting;

public sealed class SessionNoteReaderTests : IOwnFileReader
{
    private static readonly DateTime Written = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    private static readonly string Path = System.IO.Path.Combine("obj", "edits", "fast-edit.json");

    private static readonly SessionNote Note = new(
        "0123", new("elsewhere", ImmutableDictionary<string, FileState>.Empty.Add("other", default), "App", new("nwc", ["-loadpatch+"], "/app", ImmutableDictionary<string, string>.Empty),
            new("core", "interop", "metadata", "module", "browser/App.wasm", null, "methods", "startup", "record", "browser/record")),
        "/sdk/Roslyn/bincore", "/sdk", ["/out:App.dll"], "/app", "digest", Written.AddTicks(1), "/app/obj/App.dll",
        new("/task.dll", ImmutableDictionary<string, string>.Empty.Add("CreateSourceInfo", "true"), ImmutableDictionary<string, ImmutableArray<string>>.Empty.Add("References", ["/one.dll"])),
        new(["PATH"], "00ff", "digest"), ["/app", "/shared"], "/app/obj",
        ImmutableDictionary<string, FileState>.Empty.Add("/app/App.csproj", new(7, Written.AddTicks(3))), ImmutableDictionary<string, FileState>.Empty.Add("/sdk/csc.dll", new(8, Written)))
    { Program = SessionNote.ThisProgram };

    private static readonly string Mark = System.IO.Path.Combine("obj", "edits", "0123.build");

    private bool _isNewest = true;
    private byte[]? _content = JsonSerializer.SerializeToUtf8Bytes(Note, SessionNoteJsonContext.Default.SessionNote);

    OwnFile? IOwnFileReader.Read(string path, int longest)
    {
        if (path == Mark) return _isNewest ? new([], new(0, Written.AddTicks(9))) : null;
        Assert.Equal((Path, 16 << 20), (path, longest));
        return _content is null ? null : new([.. _content], new(5, Written));
    }

    private SessionNote Read() => new SessionNoteReader(System.IO.Path.GetDirectoryName(Path)!, this).Read();

    [Fact]
    public void HasAllThatTheBuildWrote()
    {
        var note = Read();

        // The folder is the one that was looked in, whatever the file says. The file itself and the mark of its build have to stay as they are.
        Assert.Equal(System.IO.Path.GetDirectoryName(Path), note.Build.Folder);
        Assert.Equal((2, new FileState(5, Written), new FileState(0, Written.AddTicks(9))), (note.Build.Note.Count, note.Build.Note[Path], note.Build.Note[Mark]));
        Assert.Equal(DateTimeKind.Utc, note.CompileStarted.Kind);
        Assert.Equal(Text(Note), Text(note with { Build = note.Build with { Folder = Note.Build.Folder, Note = Note.Build.Note } }));
    }

    private static string Text(SessionNote note) => JsonSerializer.Serialize(note, SessionNoteJsonContext.Default.SessionNote);

    [Fact]
    public void WithoutItABuildIsNeeded()
    {
        _content = null;

        Assert.Throws<BuildNeededException>(() => Read());
    }

    // A value may have another meaning in it. A version that does not say which one it is, is another one too.
    [Fact]
    public void OneOfAnotherVersionEndsTheEdits()
    {
        foreach (var program in new Guid?[] { Guid.NewGuid(), null })
        {
            _content = JsonSerializer.SerializeToUtf8Bytes(Note with { Program = program }, SessionNoteJsonContext.Default.SessionNote);

            Assert.Contains("restart dotnet watch", Assert.Throws<NoFastEditsException>(() => Read()).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AfterAnotherBuildStartedABuildIsNeeded()
    {
        _isNewest = false;

        Assert.Throws<BuildNeededException>(() => Read());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"Build\":")]
    public void ADamagedOneIsNoNote(string text)
    {
        _content = System.Text.Encoding.UTF8.GetBytes(text);

        Assert.ThrowsAny<JsonException>(() => Read());
    }
}
