// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Sessions;

public sealed class MemoryNotingOpenerTests : ISessionOpener, ILastMemoryWriter
{
    private static readonly SessionNote Note = new("one", null!, "", "", [], "", "", default, "", null, null!, ["/app"], "", [], []);
    private static readonly SessionState State = new(null!, null!, null!, null!, null, null!, null!);

    private readonly List<string> _did = [];
    private Exception? _failure;

    SessionState ISessionOpener.Open(SessionNote note, CancellationToken cancellationToken)
    {
        Assert.Same(Note, note);
        Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
        _did.Add("open");
        return _failure is null ? State : throw _failure;
    }

    void ILastMemoryWriter.Write(string notePath) => _did.Add(notePath);

    private SessionState Open() => new MemoryNotingOpener(this, this, "note").Open(Note, TestContext.Current.CancellationToken);

    [Fact]
    public void NotesItOnceTheProjectIsOpen()
    {
        Assert.Same(State, Open());

        Assert.Equal(["open", "note"], _did);
    }

    [Fact]
    public void NotesItAlsoWhereOpeningFails()
    {
        _failure = new NoFastEditsException("too much");

        Assert.Same(_failure, Assert.Throws<NoFastEditsException>(() => Open()));

        Assert.Equal(["open", "note"], _did);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("opener", () => new MemoryNotingOpener(null!, this, "note"));
        Assert.Throws<ArgumentNullException>("last", () => new MemoryNotingOpener(this, null!, "note"));
        Assert.Throws<ArgumentNullException>("notePath", () => new MemoryNotingOpener(this, this, null!));
    }
}
