// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Channels;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Hosting;

public sealed class ComposedSessionTests : ISessionComposer, ISessionOpener, IEditLoop
{
    private static readonly SessionNote First = new("one", null!, "", "", [], "", "", default, "", null, null!, [], "", [], []), Second = First with { Identity = "two" };
    private static readonly SessionState State = new(null!, null!, null!, null!, null, null!, null!);

    private readonly List<SessionNote> _composed = [], _opened = [];
    private bool _fails;

    (ISessionOpener Opener, IEditLoop Edits) ISessionComposer.Compose(SessionNote first)
    {
        _composed.Add(first);
        return _fails ? throw new FileNotFoundException("csc") : (this, this);
    }

    SessionState ISessionOpener.Open(SessionNote note, CancellationToken cancellationToken)
    {
        Assert.Equal(TestContext.Current.CancellationToken, cancellationToken);
        _opened.Add(note);
        return State;
    }

    Task<Exception?> IEditLoop.RunAsync(SessionState state, ChannelReader<FileSaved> saves)
    {
        Assert.Same(State, state);
        return Task.FromResult<Exception?>(new InvalidDataException());
    }

    [Fact]
    public async Task TheFirstBuildThatCanBeReadComposesAllSessions()
    {
        var session = new ComposedSession(this);
        Assert.Empty(_composed);

        Assert.Same(State, session.Open(First, TestContext.Current.CancellationToken));
        Assert.Same(State, session.Open(Second, TestContext.Current.CancellationToken));

        Assert.Equal([First], _composed);
        Assert.Equal([First, Second], _opened);
        Assert.IsType<InvalidDataException>(await session.RunAsync(State, Channel.CreateUnbounded<FileSaved>().Reader));
    }

    [Fact]
    public async Task WithoutACompilerThereIsNoSession()
    {
        _fails = true;
        var session = new ComposedSession(this);

        Assert.Throws<FileNotFoundException>(() => session.Open(First, TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RunAsync(State, Channel.CreateUnbounded<FileSaved>().Reader));
    }
}
