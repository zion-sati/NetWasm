// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO.Pipes;
using System.Text;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

// Over real pipes: what one side sees when the other is silent, gone, or says something else.
public sealed class LoadedCompilerCallerTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30), Short = TimeSpan.FromMilliseconds(100);
    private static readonly LoadedCompilerRequest Request = new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile)
    {
        Versions = new("a", "b", "c"),
        WholeModule = true,
    };

    private readonly MessageReader _reader = new();
    private readonly MessageWriter _writer = new();
    private IEditVerdict _verdict = new BuildVerdict();
    private byte[]? _asked, _said;

    [Fact]
    public async Task TheAnswerFollowsTheAcceptedRequest()
    {
        var answer = await Call(Long, server =>
        {
            Say(server, "{\"Kind\":0}");
            Say(server, "{\"Kind\":1,\"Lines\":[\"one\",\"two\"]}");
            _said = _reader.Read(server, LoadedCompilerRequest.Longest, Long);
        });

        Assert.Equal("{\"Protocol\":1,\"Kind\":0,\"Versions\":{\"Compiler\":\"a\",\"CommandLine\":\"b\",\"Environment\":\"c\"},\"WholeModule\":true,\"Edit\":null}",
            Encoding.UTF8.GetString(_asked!));
        Assert.Equal(LoadedCompilerAnswerKind.Compiled, answer!.Kind);
        Assert.Equal(["one", "two"], answer.Lines);
        // A build gives the page every edit that it compiles.
        Assert.Equal("{\"Protocol\":1,\"Kind\":2,\"Versions\":null,\"WholeModule\":false,\"Edit\":null}", Encoding.UTF8.GetString(_said!));
    }

    // Whoever asked for the edit does not want it, and the loaded compiler hears it at once.
    [Fact]
    public async Task AnEditThatIsNotWantedIsDropped()
    {
        _verdict = new Unwanted();

        var answer = await Call(Long, server =>
        {
            Say(server, "{\"Kind\":0}");
            Say(server, "{\"Kind\":1,\"Lines\":[\"one\"]}");
            _said = _reader.Read(server, LoadedCompilerRequest.Longest, Long);
        });

        Assert.Equal(LoadedCompilerAnswerKind.Dropped, answer!.Kind);
        Assert.Contains("\"Kind\":3", Encoding.UTF8.GetString(_said!), StringComparison.Ordinal);
    }

    // It ended meanwhile, so nothing is kept for the next edit.
    [Fact]
    public void AnEditIsKeptOnlyIfTheLoadedCompilerHearsIt()
    {
        var said = new Queue<string>(["{\"Kind\":0}", "{\"Kind\":1}"]);
        var caller = new LoadedCompilerCaller(new Closed(), new Saying(said), new TakingOne(), _verdict, TimeProvider.System);

        Assert.Equal(LoadedCompilerAnswerKind.Dropped, caller.Call(new(NewName(), new(1, default, "nwc")), Request, Long, Long)!.Kind);

        Assert.Empty(said);
    }

    [Fact]
    public async Task AnEditThatIsNotServedIsNotKept()
    {
        await Call(Long, server =>
        {
            Say(server, "{\"Kind\":0}");
            Say(server, "{\"Kind\":2}");
            _said = _reader.Read(server, LoadedCompilerRequest.Longest, Long);
        });

        Assert.Null(_said);
    }

    [Fact]
    public async Task OneThatEndsHasNoAnswer()
    {
        Assert.Null(await Call(Long, static _ => { }));
        // Unless it said that it works on the request.
        Assert.Equal(LoadedCompilerAnswerKind.Accepted, (await Call(Long, server => Say(server, "{\"Kind\":0}")))!.Kind);
    }

    [Theory]
    [InlineData("{\"Kind\":1}")]
    [InlineData("null")]
    [InlineData("{")]
    public async Task WhatDoesNotAcceptTheRequestHasNoAnswer(string first) => Assert.Null(await Call(Long, server =>
    {
        Say(server, first);
        // It has left by now, and on Windows nobody can write to it any more.
        _writer.Write(server, "{\"Kind\":1}"u8.ToArray(), Long);
    }));

    [Fact]
    public async Task OneThatIsSilentHasNoAnswer()
    {
        var name = NewName();
        await using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        var answer = Task.Run(() => Caller().Call(new(name, new(1, default, "nwc")), Request, Short, Long), TestContext.Current.CancellationToken);

        Assert.Null(await answer.WaitAsync(Long, TestContext.Current.CancellationToken));
    }

    // It works on the request for longer than the asking nwc waits.
    [Fact]
    public void OneThatTakesTooLongHasSaidThatItWorks()
    {
        var caller = new LoadedCompilerCaller(new Closed(), new Saying(new(["{\"Kind\":0}"])), new TakingOne(), _verdict, TimeProvider.System);

        Assert.Equal(LoadedCompilerAnswerKind.Accepted, caller.Call(new(NewName(), new(1, default, "nwc")), Request, Long, Short)!.Kind);
    }

    [Fact]
    public void WhereNobodyListensThereIsNoAnswer()
    {
        var note = new LoadedCompilerNote(NewName(), new(1, default, "nwc"));

        Assert.Null(Caller().Call(note, Request, Short, Short));
        Assert.Null(new PipeConnector().Connect(note.Name, TimeSpan.Zero));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void AMessageOverTheLimitIsNone(int length)
    {
        using var stream = new MemoryStream([.. BitConverter.GetBytes(length), 1, 2, 3, 4, 5]);

        Assert.Null(_reader.Read(stream, 4, Long));
    }

    [Fact]
    public void AMessageTheOtherSideDoesNotTakeIsNotWritten()
    {
        Assert.False(_writer.Write(new Closed(), [1], Long));
        Assert.Throws<ArgumentNullException>("stream", () => _writer.Write(null!, [], Long));
        Assert.Throws<ArgumentNullException>("message", () => _writer.Write(new MemoryStream(), null!, Long));
        Assert.Throws<ArgumentNullException>("stream", () => _reader.Read(null!, 1, Long));
    }

    // Connecting used up the time.
    [Fact]
    public void NoTimeIsLeftBelowNone()
    {
        var limits = new Limits();

        Assert.Null(new LoadedCompilerCaller(new Closed(), _reader, limits, _verdict, limits).Call(new(NewName(), new(1, default, "nwc")), Request, Short, Long));

        Assert.Equal(TimeSpan.Zero, limits.Given);
    }

    [Fact]
    public void ARequestThatIsNotTakenHasNoAnswer() =>
        Assert.Null(new LoadedCompilerCaller(new Closed(), _reader, _writer, _verdict, TimeProvider.System).Call(new(NewName(), new(1, default, "nwc")), Request, Long, Long));

    [Fact]
    public void NeedsItsInputs()
    {
        var pipes = new PipeConnector();
        Assert.Throws<ArgumentNullException>("pipes", () => new LoadedCompilerCaller(null!, _reader, _writer, _verdict, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("reader", () => new LoadedCompilerCaller(pipes, null!, _writer, _verdict, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("writer", () => new LoadedCompilerCaller(pipes, _reader, null!, _verdict, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("verdict", () => new LoadedCompilerCaller(pipes, _reader, _writer, null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>("clock", () => new LoadedCompilerCaller(pipes, _reader, _writer, _verdict, null!));
        Assert.Throws<ArgumentNullException>("compiler", () => Caller().Call(null!, Request, Long, Long));
        Assert.Throws<ArgumentNullException>("request", () => Caller().Call(new(NewName(), new(1, default, "nwc")), null!, Long, Long));
        Assert.Throws<ArgumentException>("name", () => pipes.Connect("", Long));
    }

    private async Task<LoadedCompilerAnswer?> Call(TimeSpan accepts, Action<Stream> serve)
    {
        var name = NewName();
        await using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var call = Task.Run(() => Caller().Call(new(name, new(1, default, "nwc")), Request, accepts, Long), TestContext.Current.CancellationToken);
        await server.WaitForConnectionAsync(TestContext.Current.CancellationToken);
        await Task.Run(() =>
        {
            _asked = _reader.Read(server, LoadedCompilerRequest.Longest, Long);
            serve(server);
        }, TestContext.Current.CancellationToken);
        server.Dispose();
        return await call;
    }

    private LoadedCompilerCaller Caller() => new(new PipeConnector(), _reader, _writer, _verdict, TimeProvider.System);

    private void Say(Stream server, string message) => Assert.True(_writer.Write(server, Encoding.UTF8.GetBytes(message), Long));

    private static string NewName() => Guid.NewGuid().ToString("N");

    private sealed class Unwanted : IEditVerdict
    {
        public bool Keeps(LoadedCompilerAnswer answer)
        {
            Assert.Equal(["one"], answer.Lines);
            return false;
        }
    }

    private sealed class Saying(Queue<string> messages) : IMessageReader
    {
        // Null once the time is up.
        public byte[]? Read(Stream stream, int longest, TimeSpan limit) => messages.TryDequeue(out var message) ? Encoding.UTF8.GetBytes(message) : null;
    }

    private sealed class TakingOne : IMessageWriter
    {
        private bool _isTaken;

        public bool Write(Stream stream, byte[] message, TimeSpan limit)
        {
            var takes = !_isTaken;
            _isTaken = true;
            return takes;
        }
    }

    // Each look at the clock is a minute after the last.
    private sealed class Limits : TimeProvider, IMessageWriter
    {
        private long _minutes;

        public TimeSpan? Given { get; private set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => TimeSpan.TicksPerMinute * _minutes++;

        public bool Write(Stream stream, byte[] message, TimeSpan limit)
        {
            Given = limit;
            return false;
        }
    }

    // The other side went away.
    private sealed class Closed : MemoryStream, IPipeConnector
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("closed");

        public Stream? Connect(string name, TimeSpan limit) => this;
    }
}
