// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Files;
using Xunit;

namespace NetWasm.FastEdits.Tests.Builds;

// What a build notes before it reads a file, and what of it holds at the end of the build.
public sealed class InputNoteTests : TimeProvider, IFileStateReader, IFileDigester
{
    private const string Input = "/app/Main.axaml";
    private const string Generated = "/app/obj/generated.props";

    private static readonly DateTime Start = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    private static readonly DateTime Old = Start.AddDays(-1);

    private readonly Dictionary<string, (FileState State, string? Content)> _files = [];
    private DateTime _now = Start;

    public override DateTimeOffset GetUtcNow() => _now;

    FileState? IFileStateReader.Read(string path) => _files.TryGetValue(path, out var file) ? file.State : null;

    string? IFileDigester.Digest(string path) => _files.TryGetValue(path, out var file) ? file.Content : null;

    private void Save(string path, DateTime written, string? content = "text") => _files[path] = (new(4, written), content);

    private static InputsNote Empty() => new("one", Start, "/app/obj/", ImmutableDictionary<string, NotedInput>.Empty);

    private InputsNote Note(string path, DateTime? read = null) => new InputNoter(this, this, this).Note(Empty(), [path], read);

    // At the end of a build that takes ten seconds.
    private FileState? AtTheEnd(InputsNote note, string path)
    {
        _now = Start.AddSeconds(10);
        return new InputStateFinder(this, this, this).Find(note, [path]).TryGetValue(path, out var state) ? state : null;
    }

    // The process then finds that the file is another one, and asks for a build.
    [Theory]
    [InlineData(3)]
    // As when an older file is moved over it.
    [InlineData(-90000)]
    public void AFileThatChangesDuringTheBuildIsNotedAsItWas(int seconds)
    {
        Save(Input, Old);
        var note = Note(Input);
        Save(Input, Start.AddSeconds(seconds));

        Assert.Equal(new(4, Old), AtTheEnd(note, Input));
    }

    // Within the two seconds in which two saves can look the same.
    [Theory]
    [InlineData(Input, -3, 0.1)]
    [InlineData(Input, -3, 1.9)]
    [InlineData(Generated, -1, 0.1)]
    public void AFileThatIsSavedRightAfterTheBuildIsNotLost(string path, double before, double after)
    {
        Save(path, Start.AddSeconds(before));
        var states = new InputStateFinder(this, this, this).Find(Note(path), [path]);
        new InputChecker(this).Check(states);
        Save(path, Start.AddSeconds(after), "TEXT");

        Assert.Equal(path + " changed.", Assert.Throws<BuildNeededException>(() => new InputChecker(this).Check(states)).Message);
    }

    [Fact]
    public void AFileThatIsGoneByThenStaysNoted()
    {
        Save(Input, Old);
        var note = Note(Input);
        _files.Clear();

        Assert.Equal(new(4, Old), AtTheEnd(note, Input));
    }

    // A second save within one step of the file system's clock, after the build has read the file.
    [Theory]
    [InlineData("text", true)]
    [InlineData("TEXT", false)]
    [InlineData(null, false)]
    public void AFileThatWasJustSavedIsComparedByItsContent(string? content, bool same)
    {
        var saved = Start.AddSeconds(-1.9);
        Save(Input, saved);
        var note = Note(Input);
        Save(Input, saved, content);

        Assert.Equal(same ? new(4, saved) : FileState.Unknown, AtTheEnd(note, Input));
    }

    // It could still be saved again and have the same state. A small project is built in less time than that: if what its build
    // writes counted as well, dotnet watch would build it again right after each start.
    [Theory]
    [InlineData(Input, "text", false)]
    [InlineData(Generated, "text", true)]
    [InlineData(Generated, "TEXT", false)]
    public void AFileThatIsStillYoungAtTheEndIsKnownOnlyWhereNobodySavesOne(string path, string content, bool known)
    {
        var written = Start.AddSeconds(8.1);
        Save(path, written);
        _now = Start.AddSeconds(9);
        var note = Note(path);
        Save(path, written, content);

        Assert.Equal(known ? new(4, written) : FileState.Unknown, AtTheEnd(note, path));
    }

    [Fact]
    public void OnlyAYoungFileIsRead()
    {
        Save(Input, Start.AddSeconds(-2));

        Assert.Equal(new(new(4, Start.AddSeconds(-2)), null), Note(Input).Files[Input]);
    }

    [Fact]
    public void AYoungFileThatCannotBeReadIsNotKnown()
    {
        Save(Input, Start, content: null);

        Assert.Equal(new(FileState.Unknown, null), Note(Input).Files[Input]);
    }

    // MSBuild has read the project by the time that anything can be noted.
    [Theory]
    [InlineData(Input, -1.001, true)]
    [InlineData(Input, -1, false)]
    [InlineData(Input, 0.5, false)]
    // The restore writes these right before.
    [InlineData(Generated, -0.001, true)]
    [InlineData(Generated, 0, false)]
    public void AFileOfTheProjectCountsAsItWasReadOnlyIfItIsOlder(string path, double seconds, bool known)
    {
        var written = Start.AddSeconds(seconds);
        Save(path, written);
        _now = Start.AddSeconds(3);

        Assert.Equal(known ? new(4, written) : FileState.Unknown, AtTheEnd(Note(path, read: Start), path));
    }

    // Once the build knows more files, the ones from before may have changed already.
    [Fact]
    public void ANotedFileKeepsItsState()
    {
        Save(Input, Old);
        var note = Note(Input);
        Save(Input, Start);
        Save(Generated, Old);

        note = new InputNoter(this, this, this).Note(note, [Input, Generated, "/app/none"], read: null);

        Assert.Equal(2, note.Files.Count);
        Assert.Equal((new(4, Old), new(4, Old)), (AtTheEnd(note, Input), AtTheEnd(note, Generated)));
    }

    [Theory]
    [InlineData(Input, -0.001, true)]
    [InlineData(Input, 0, false)]
    // Only builds write there.
    [InlineData(Generated, 5, true)]
    public void AFileThatNobodyNotedMustBeOlderThanTheBuild(string path, double seconds, bool known)
    {
        Save(path, Start.AddSeconds(seconds));

        Assert.Equal(known ? new(4, Start.AddSeconds(seconds)) : FileState.Unknown, AtTheEnd(Empty(), path));
    }

    [Fact]
    public void AFileThatIsNotThereIsNoInput() => Assert.Null(AtTheEnd(Empty(), Input));
}
