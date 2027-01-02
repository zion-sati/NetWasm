// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading.Channels;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Hosting;

/// <summary>The process ends with its server, whatever still runs.</summary>
public sealed class ServerSessionTests : IServerReader, ISessionHost, ISessionNoteReader, ISessionOpener, IEditLoop, IServerWriter, IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Clock _clock = new();
    private readonly StringWriter _log = new();
    private readonly TaskCompletionSource<ChannelWriter<ServerMessage>> _server = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _isRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim _isOpening = new(), _canOpen = new();
    private Func<ChannelReader<ServerMessage>, Task> _host = static async messages =>
    {
        while (await messages.WaitToReadAsync(CancellationToken.None)) messages.TryRead(out _);
    };

    public void Dispose()
    {
        _canOpen.Set();
        _log.Dispose();
    }

    Task IServerReader.ReadAsync(ChannelWriter<ServerMessage> messages)
    {
        _server.SetResult(messages);
        return _isRead.Task;
    }

    Task ISessionHost.RunAsync(ChannelReader<ServerMessage> messages) => _host(messages);

    SessionNote ISessionNoteReader.Read() => null!;

    // Does not look at whether it should stop, as a generator need not.
    SessionState ISessionOpener.Open(SessionNote note, CancellationToken cancellationToken)
    {
        _isOpening.Set();
        _canOpen.Wait(CancellationToken.None);
        throw new OperationCanceledException();
    }

    Task<Exception?> IEditLoop.RunAsync(SessionState state, ChannelReader<FileSaved> saves) => throw new NotSupportedException();

    Task IServerWriter.WriteAsync(Answer answer) => answer.Kind == AnswerKind.Loading ? Task.CompletedTask : throw new NotSupportedException();

    private Task Run() => new ServerSession(this, this, _clock, _log).RunAsync();

    private async Task EndServer(Exception? failure = null)
    {
        (await _server.Task).Complete(failure);
        _isRead.SetResult();
    }

    [Theory]
    [InlineData(1)]
    // The second waits for the end of the first.
    [InlineData(2)]
    public async Task DoesNotWaitForWhatNeverReturns(int builds)
    {
        _host = new SessionHost(this, this, this, this, _log).RunAsync;
        var session = Run();
        for (var i = 0; i < builds; i++) Assert.True((await _server.Task).TryWrite(ServerMessage.Load));
        Assert.True(_isOpening.Wait(Limit, TestContext.Current.CancellationToken));
        Assert.Empty(_clock.Waits);

        await EndServer();

        await session.WaitAsync(Limit, TestContext.Current.CancellationToken);
        Assert.Equal([TimeSpan.FromSeconds(5)], _clock.Waits);
        Assert.Equal("The server ended, and what it had asked for still ran 5 s later." + Environment.NewLine, _log.ToString());
    }

    [Fact]
    public async Task WaitsALittleForWhatEnds()
    {
        _clock.Stands = true;
        var last = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _host = _ => last.Task;
        var session = Run();
        await EndServer();
        await _clock.IsAsked.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
        Assert.False(session.IsCompleted);

        last.SetResult();

        await session.WaitAsync(Limit, TestContext.Current.CancellationToken);
        Assert.Empty(_log.ToString());
    }

    // The process ends with it, and the server learns it from that.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFailureEndsIt(bool isOfTheServer)
    {
        _clock.Stands = true;
        // Also one that looks like the end of the wait.
        var failure = new TimeoutException("no");
        if (!isOfTheServer) _host = _ => Task.FromException(failure);
        var session = Run();
        if (isOfTheServer) await EndServer(failure);

        Assert.Same(failure, await Assert.ThrowsAsync<TimeoutException>(() => session.WaitAsync(Limit, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public void NeedsALog() => Assert.Throws<ArgumentNullException>("log", () => new ServerSession(this, this, _clock, null!));

    private sealed class Clock : TimeProvider
    {
        public List<TimeSpan> Waits { get; } = [];
        public TaskCompletionSource IsAsked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Stands { get; set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waits.Add(dueTime);
            IsAsked.TrySetResult();
            return base.CreateTimer(callback, state, Stands ? Timeout.InfiniteTimeSpan : TimeSpan.Zero, period);
        }
    }
}
