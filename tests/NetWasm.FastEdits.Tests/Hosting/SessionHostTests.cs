// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Channels;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Hosting;

public sealed class SessionHostTests : ISessionNoteReader, ISessionOpener, IEditLoop, IServerWriter, IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    private static readonly SessionNote Note = new("one", null!, "", "", [], "", "", default, "", null, null!, ["/app"], "", [], []);
    private static readonly SessionState State = new(null!, null!, null!, null!, null, null!, null!);

    private readonly Channel<ServerMessage> _messages = Channel.CreateUnbounded<ServerMessage>();
    private readonly Channel<Answer> _answers = Channel.CreateUnbounded<Answer>();
    private readonly Channel<ChannelReader<FileSaved>> _loops = Channel.CreateUnbounded<ChannelReader<FileSaved>>();
    private readonly Task _host;
    private readonly StringWriter _log = new();
    private Func<SessionNote> _read = static () => Note;
    private Func<CancellationToken, SessionState> _open = static _ => State;
    private Func<ChannelReader<FileSaved>, Task<Exception?>> _edit = static async saves =>
    {
        while (await saves.WaitToReadAsync(CancellationToken.None)) saves.TryRead(out _);
        return null;
    };

    public SessionHostTests() => _host = new SessionHost(this, this, this, this, _log).RunAsync(_messages.Reader);

    public void Dispose() => _log.Dispose();

    // What only the kind of an exception tells apart, and some that nobody expects.
    public static TheoryData<Type> Unexpected => new(typeof(KeyNotFoundException), typeof(OutOfMemoryException), typeof(IOException), typeof(OperationCanceledException), typeof(NullReferenceException));

    SessionNote ISessionNoteReader.Read() => _read();

    SessionState ISessionOpener.Open(SessionNote note, CancellationToken cancellationToken)
    {
        Assert.Same(Note, note);
        return _open(cancellationToken);
    }

    async Task<Exception?> IEditLoop.RunAsync(SessionState state, ChannelReader<FileSaved> saves)
    {
        Assert.Same(State, state);
        await _loops.Writer.WriteAsync(saves, CancellationToken.None);
        return await _edit(saves);
    }

    Task IServerWriter.WriteAsync(Answer answer) => _answers.Writer.WriteAsync(answer).AsTask();

    private void Say(ServerMessage message) => Assert.True(_messages.Writer.TryWrite(message));

    private async Task<Answer> Heard() => await _answers.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit);

    private async Task<ChannelReader<FileSaved>> Loop() => await _loops.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit);

    // The server knows with it that whatever was said before is about another build.
    private async Task Load()
    {
        Say(ServerMessage.Load);
        Assert.Equal(AnswerKind.Loading, (await Heard()).Kind);
    }

    // Nothing was said that the test has not heard.
    private async Task End()
    {
        _messages.Writer.Complete();
        await _host.WaitAsync(Limit, TestContext.Current.CancellationToken);
        Assert.False(_answers.Reader.TryRead(out _));
    }

    [Fact]
    public async Task EachSaveIsAnEditUntilTheServerEnds()
    {
        var saved = Channel.CreateUnbounded<bool>();
        _edit = async saves =>
        {
            while (await saves.WaitToReadAsync(CancellationToken.None))
            {
                saves.TryRead(out var save);
                saved.Writer.TryWrite(save.HasOtherFiles);
            }
            return null;
        };
        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);

        for (var i = 0; i < 2; i++)
        {
            var isOther = i > 0;
            Say(isOther ? ServerMessage.Files : ServerMessage.Changed);
            Assert.Equal(isOther, await saved.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit, TestContext.Current.CancellationToken));
        }

        await End();
    }

    // Of the loop's failures none is left to chance, whether it gives them back or not.
    [Theory]
    [MemberData(nameof(Unexpected))]
    public async Task WhateverEndsTheEditsNeedsABuild(Type kind)
    {
        foreach (var isThrown in new[] { false, true })
        {
            var failure = (Exception)Activator.CreateInstance(kind)!;
            _edit = isThrown ? _ => throw failure : _ => Task.FromResult<Exception?>(failure);
            await Load();
            Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);

            var answer = await Heard();

            Assert.Equal(AnswerKind.Failed, answer.Kind);
            Assert.True(answer.NeedsBuild);
            Assert.Equal($"{kind}: {failure.Message}", Assert.Single(answer.Lines));
            Assert.Contains(failure.ToString(), _log.ToString(), StringComparison.Ordinal);
        }
        await End();
    }

    [Theory]
    [MemberData(nameof(Unexpected))]
    public async Task WhateverKeepsTheEditsFromStartingNeedsABuild(Type kind)
    {
        var failure = (Exception)Activator.CreateInstance(kind)!;
        _open = _ => throw failure;
        await Load();
        var opened = await Heard();
        _read = () => throw failure;
        await Load();
        var read = await Heard();

        Assert.All([opened, read], static answer => Assert.Equal((AnswerKind.Failed, true), (answer.Kind, answer.NeedsBuild)));
        await End();
    }

    [Fact]
    public async Task AnEditForABuildEndsTheEditsUntilThen()
    {
        _edit = static _ => Task.FromResult<Exception?>(new BuildNeededException("a reason"));
        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);

        var answer = await Heard();
        Assert.Equal((AnswerKind.Build, true, "a reason"), (answer.Kind, answer.NeedsBuild, Assert.Single(answer.Lines)));

        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);
        Assert.Equal(AnswerKind.Build, (await Heard()).Kind);
        await End();
    }

    // The new process looks at the files itself.
    [Fact]
    public async Task ABuildWithAnotherCompilerNeedsANewProcess()
    {
        _open = static _ => throw new NewProcessException("a reason");
        await Load();

        var answer = await Heard();

        Assert.Equal((AnswerKind.Restart, false, "a reason"), (answer.Kind, answer.NeedsBuild, Assert.Single(answer.Lines)));
        Assert.Empty(_log.ToString());
        await End();
    }

    // What the page has may be wrong then.
    [Fact]
    public async Task AnEditThatABuildMakesOtherwiseIsTheLast()
    {
        _edit = static _ => Task.FromResult<Exception?>(new NoFastEditsException("a reason"));
        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);

        var answer = await Heard();

        Assert.Equal((AnswerKind.Off, true, "a reason"), (answer.Kind, answer.NeedsBuild, Assert.Single(answer.Lines)));
        await End();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AProjectWithoutFastEditsNeedsABuildOnlyIfAFileWasSaved(bool isSaved)
    {
        using var go = new ManualResetEventSlim();
        _open = _ =>
        {
            Assert.True(go.Wait(Limit, CancellationToken.None));
            throw new NoFastEditsException("a reason");
        };
        await Load();
        // The host takes the second only once it has passed on the first.
        for (var i = 0; isSaved && i < 2; i++) Say(ServerMessage.Changed);
        Assert.True(SpinWait.SpinUntil(() => _messages.Reader.Count == 0, Limit));
        go.Set();

        var answer = await Heard();

        Assert.Equal((AnswerKind.Off, isSaved), (answer.Kind, answer.NeedsBuild));
        await End();
    }

    [Fact]
    public async Task ABuildEndsTheEditsBeforeIt()
    {
        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);
        var first = await Loop();

        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);
        var second = await Loop();

        Assert.True(first.Completion.IsCompleted);
        Assert.False(second.Completion.IsCompleted);
        await End();
        Assert.True(second.Completion.IsCompleted);
    }

    [Fact]
    public async Task ABuildStopsACheckOfTheOneBefore()
    {
        var opened = new TaskCompletionSource();
        _open = stop =>
        {
            _open = static _ => State;
            opened.SetResult();
            Assert.True(stop.WaitHandle.WaitOne(Limit));
            throw new OperationCanceledException(stop);
        };
        await Load();
        await opened.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);

        await Load();

        // The first has nothing to say any more.
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);
        await End();
        Assert.Empty(_log.ToString());
    }

    // Or a fault that shows only beside builds would never be seen.
    [Theory]
    [InlineData(typeof(IOException), true)]
    [InlineData(typeof(BuildNeededException), false)]
    public async Task AFailureBesideABuildIsLogged(Type kind, bool isLogged)
    {
        var failure = kind == typeof(IOException) ? new IOException() : (Exception)new BuildNeededException("a reason");
        _edit = async saves =>
        {
            _edit = static async next =>
            {
                await next.Completion;
                return null;
            };
            await saves.Completion;
            return failure;
        };
        await Load();
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);
        await Loop();

        await Load();

        // The server is not told.
        Assert.Equal(AnswerKind.Ready, (await Heard()).Kind);
        await End();
        Assert.Equal(isLogged ? failure + Environment.NewLine : "", _log.ToString());
    }

    // The process ends then, and the server builds.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task AServerThatCannotBeToldEndsTheProcess(int heard)
    {
        var host = new SessionHost(this, this, this, new Deaf(heard), _log);
        var messages = Channel.CreateUnbounded<ServerMessage>();
        messages.Writer.TryWrite(ServerMessage.Load);

        await Assert.ThrowsAsync<IOException>(() => host.RunAsync(messages.Reader).WaitAsync(Limit, TestContext.Current.CancellationToken));
        await End();
    }

    [Fact]
    public async Task ASaveBeforeAnyBuildIsNoEdit()
    {
        Say(ServerMessage.Changed);
        await End();
    }

    [Fact]
    public async Task NeedsItsInputs()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("messages", () => new SessionHost(this, this, this, this, _log).RunAsync(null!));
        Assert.Throws<ArgumentNullException>("log", () => new SessionHost(this, this, this, this, null!));
        await Assert.ThrowsAsync<ArgumentNullException>("result", () => new EditAnswerer(this).ReportAsync(null!, 0));
        await End();
    }

    [Theory]
    [InlineData("Placed", "Placed", "a.cs(1,1): warning")]
    [InlineData("Placed", "Placed", "")]
    [InlineData("Held", "Edit", "a.cs(1,1): error")]
    [InlineData("Nothing", "Edit", "")]
    [InlineData("Shown", "Edit", "a.cs(1,1): warning")]
    // Or nobody would know that an error is gone.
    [InlineData("Shown", "Edit", "", "NetWasm: The page has this code already.")]
    public async Task AnEditIsToldWithItsLines(string outcome, string kind, string line, string? expected = null)
    {
        await new EditAnswerer(this).ReportAsync(new(State, Enum.Parse<EditOutcome>(outcome), line.Length == 0 ? [] : [line]), 3);

        var answer = await Heard();
        Assert.Equal((kind, false, expected ?? line), (answer.Kind.ToString(), answer.NeedsBuild, string.Join('\n', answer.Lines)));
        Assert.Equal(3, answer.Saves);
        await End();
    }

    // Hears so many answers before it is gone.
    private sealed class Deaf(int heard) : IServerWriter
    {
        private int _heard = heard;

        public Task WriteAsync(Answer answer) => _heard-- > 0 ? Task.CompletedTask : throw new IOException("the pipe is closed");
    }
}
