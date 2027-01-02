// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Sessions;

public sealed class LoadedCodeOpenerTests : ISessionOpener, IInputChecker, IEditChecker
{
    private static readonly SessionState State = new(null!, null!, null!, null!, null, null!, null!);
    private static readonly FileState Old = new(1, new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
    private static readonly FileState New = Old with { Written = Old.Written.AddTicks(1) };

    private readonly List<SessionNote> _opened = [];
    private readonly List<IReadOnlyDictionary<string, FileState>> _checked = [];
    private LoadedCodeOpener? _opener;
    private Exception? _loaded;

    SessionState ISessionOpener.Open(SessionNote note, CancellationToken cancellationToken)
    {
        // Looked at before anything of it is loaded.
        Assert.Same(note.Code, _checked[^1]);
        _opened.Add(note);
        return State;
    }

    void IInputChecker.Check(IReadOnlyDictionary<string, FileState> inputs) => _checked.Add(inputs);

    void IEditChecker.Check(SessionState state, CancellationToken cancellationToken)
    {
        Assert.Same(State, state);
        if (_loaded is not null) throw _loaded;
    }

    private static SessionNote Note(params (string Path, FileState State)[] code) =>
        new("one", null!, "compiler", "build", [], "", "", default, "", null, null!, [], "", [], code.ToImmutableDictionary(static file => file.Path, static file => file.State));

    // The process is started with the first build.
    private SessionState Open(SessionNote note) => (_opener ??= new(this, this, this, note)).Open(note, TestContext.Current.CancellationToken);

    [Fact]
    public void OpensEachBuildWithTheSameCode()
    {
        var (first, second) = (Note(("csc", Old)), Note(("csc", Old), ("generator", Old)));

        Assert.Same(State, Open(first));
        Assert.Same(State, Open(second));

        Assert.Equal([first, second], _opened);
    }

    [Fact]
    public void ALoadedFileThatABuildChangedNeedsANewProcess()
    {
        Open(Note(("csc", Old), ("generator", Old)));

        Assert.Contains("generator", Assert.Throws<NewProcessException>(() => Open(Note(("csc", Old), ("generator", New)))).Message, StringComparison.Ordinal);
        Assert.Single(_opened);
    }

    // It was taken out of the project and is back.
    [Fact]
    public void AFileIsRememberedWhenABuildDoesNotUseIt()
    {
        Open(Note(("generator", Old)));
        Open(Note());

        Assert.Throws<NewProcessException>(() => Open(Note(("generator", New))));
    }

    [Fact]
    public void AnotherCompilerNeedsANewProcess()
    {
        Open(Note());

        Assert.Throws<NewProcessException>(() => Open(Note() with { CompilerFolder = "other" }));
        Assert.Throws<NewProcessException>(() => Open(Note() with { BuildFolder = "other" }));
        Assert.Single(_opened);
    }

    // It looks for the C# compiler where the note said that it read first. Another build may have ended before the edits are opened.
    [Fact]
    public void TheBuildThatStartedTheProcessCounts()
    {
        _opener = new(this, this, this, Note(("csc", Old)));

        Assert.Contains("csc", Assert.Throws<NewProcessException>(() => Open(Note(("csc", New)))).Message, StringComparison.Ordinal);
        Assert.Throws<NewProcessException>(() => Open(Note(("csc", Old)) with { CompilerFolder = "other" }));
        Assert.Empty(_opened);
    }

    // Whatever the project loads is there only once it is open.
    [Fact]
    public void ALibraryThatTheBuildDoesNotNameEndsTheEdits()
    {
        _loaded = new NoFastEditsException("other.dll");

        Assert.Same(_loaded, Assert.Throws<NoFastEditsException>(() => Open(Note(("csc", Old)))));
        Assert.Single(_opened);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("sessions", () => new LoadedCodeOpener(null!, this, this, Note()));
        Assert.Throws<ArgumentNullException>("inputs", () => new LoadedCodeOpener(this, null!, this, Note()));
        Assert.Throws<ArgumentNullException>("loaded", () => new LoadedCodeOpener(this, this, null!, Note()));
        Assert.Throws<ArgumentNullException>("first", () => new LoadedCodeOpener(this, this, this, null!));
        Assert.Throws<ArgumentNullException>("note", () => new LoadedCodeOpener(this, this, this, Note()).Open(null!, TestContext.Current.CancellationToken));
    }
}
