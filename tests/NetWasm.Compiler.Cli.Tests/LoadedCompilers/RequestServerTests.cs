// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class RequestServerTests
{
    private const string Request = """{"Protocol":1,"Kind":0,"Versions":{"Compiler":"a","CommandLine":"b","Environment":"c"},"WholeModule":true}""";
    private static readonly LoadedCompilerStart Start = new("name", "note", "server", new("nwc", [], "", ""), []);
    private static readonly LoadedCompilerVersions Versions = new("a", "b", "c");
    private readonly World _world = new();

    [Fact]
    public void CompilesAndGivesTheLines()
    {
        _world.Message = Request;
        _world.Lines = ["one"];
        _world.Verdict = "{\"Protocol\":1,\"Kind\":2}";

        Assert.True(Serve());

        Assert.Equal(["{\"Kind\":0,\"Lines\":[]}", "compile whole", "{\"Kind\":1,\"Lines\":[\"one\"]}"], _world.Did);
        Assert.Equal([TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(2)], _world.Limits);
    }

    // Dropped, gone without a word, or something else.
    [Theory]
    [InlineData("{\"Protocol\":1,\"Kind\":3}")]
    [InlineData(null)]
    [InlineData("{\"Protocol\":1,\"Kind\":0}")]
    [InlineData("{")]
    public void AnEditThatIsNotKeptIsDropped(string? verdict)
    {
        _world.Message = Request;
        _world.Lines = [];
        _world.Verdict = verdict;

        Assert.True(Serve());

        Assert.Equal("drop", _world.Did[^1]);
    }

    [Fact]
    public void AnEditWhoseAnswerNobodyTakesIsDropped()
    {
        _world.Message = Request;
        _world.Lines = [];
        _world.Takes = 1;
        _world.Verdict = "{\"Protocol\":1,\"Kind\":2}";

        Assert.True(Serve());

        Assert.Equal("drop", _world.Did[^1]);
    }

    [Fact]
    public void AnEditThatIsNotServedIsSaidSo()
    {
        _world.Message = Request.Replace("true", "false", StringComparison.Ordinal);

        Assert.True(Serve());

        Assert.Equal(["{\"Kind\":0,\"Lines\":[]}", "compile patch", "{\"Kind\":2,\"Lines\":[]}"], _world.Did);
    }

    [Theory]
    [InlineData("\"Compiler\":\"a\"", "\"Compiler\":\"x\"", "\"another compiler or project folder\"")]
    [InlineData("\"CommandLine\":\"b\"", "\"CommandLine\":\"x\"", "\"another command line\"")]
    [InlineData("\"Environment\":\"c\"", "\"Environment\":\"x\"", "\"another environment\"")]
    [InlineData("\"Versions\"", "\"None\"", "\"another compiler or project folder\",\"another command line\",\"another environment\"")]
    [InlineData("\"Protocol\":1", "\"Protocol\":2", "\"another protocol\"")]
    [InlineData("\"Kind\":0", "\"Kind\":1", "\"asked to\"")]
    public void EndsForAnotherVersionOrWhenAsked(string from, string to, string why)
    {
        _world.Message = Request.Replace(from, to, StringComparison.Ordinal);

        Assert.False(Serve());

        Assert.Equal(["{\"Kind\":0,\"Lines\":[]}", $"{{\"Kind\":3,\"Lines\":[{why}]}}"], _world.Did);
    }

    [Fact]
    public void EndsForAClientWithOtherRights()
    {
        _world.Message = Request;
        _world.HasOtherRights = true;

        Assert.False(Serve());

        Assert.Equal(["{\"Kind\":0,\"Lines\":[]}", "{\"Kind\":3,\"Lines\":[\"other rights\"]}"], _world.Did);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    [InlineData("null")]
    public void AClientThatSaysNothingUsefulIsDropped(string? message)
    {
        _world.Message = message;

        Assert.True(Serve());

        Assert.Empty(_world.Did);
    }

    [Fact]
    public void NothingIsCompiledForAClientThatIsGone()
    {
        _world.Message = Request;
        _world.Takes = 0;

        Assert.True(Serve());

        Assert.Single(_world.Did);
    }

    // The next build would wait for it.
    [Fact]
    public async Task ASilentClientGetsFiveSeconds()
    {
        var name = Guid.NewGuid().ToString("N");
        using var listener = new PipeListenerFactory(new UserPipeCreator(new PipeFileLocator())).Create(name);
        await using var silent = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        await silent.ConnectAsync(TestContext.Current.CancellationToken);
        var server = new RequestServer(new RequestReader(new MessageReader()), new MessageWriter(), _world, _world, _world, _world);

        await using var client = listener.Accept(TimeSpan.FromSeconds(30))!;
        var served = Task.Run(() => server.Serve(client, Start, Versions), TestContext.Current.CancellationToken);

        Assert.True(await served.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken));
        Assert.Empty(_world.Did);
    }

    [Fact]
    public async Task TheNextClientWaitsWhileOneIsServed()
    {
        var name = Guid.NewGuid().ToString("N");
        using var listener = new PipeListener(name, new UserPipeCreator(new PipeFileLocator()));
        Assert.Null(listener.Accept(TimeSpan.Zero));
        await using var first = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        await first.ConnectAsync(TestContext.Current.CancellationToken);
        var served = listener.Accept(TimeSpan.FromSeconds(30))!;
        await using var second = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        await second.ConnectAsync(TestContext.Current.CancellationToken);
        // On Windows a write waits until somebody reads it.
        var later = Task.Run(() => second.WriteByte(2), TestContext.Current.CancellationToken);
        var now = Task.Run(() => first.WriteByte(1), TestContext.Current.CancellationToken);

        Assert.Equal(1, served.ReadByte());
        await now;
        await served.DisposeAsync();
        await using var next = listener.Accept(TimeSpan.FromSeconds(30))!;
        Assert.Equal(2, next.ReadByte());
        await later;
    }

    // Another user's, for example.
    [Fact]
    public async Task AConnectionThatFailsIsNotTheEnd()
    {
        var name = Guid.NewGuid().ToString("N");
        var pipes = new KeepingPipes();
        using var listener = new PipeListener(name, pipes);

        await pipes.Last!.DisposeAsync();

        Assert.Null(listener.Accept(TimeSpan.FromSeconds(30)));
        await using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        using var served = listener.Accept(TimeSpan.FromSeconds(30));
        Assert.NotNull(served);
    }

    // Any program of the user could write the user's files itself; nobody else gets in.
    [Fact]
    public void OnlyTheUserOpensThePipe()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe is no file there.");
        // For the analyzer.
        if (OperatingSystem.IsWindows()) return;
        var name = Guid.NewGuid().ToString("N");
        var socket = Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + name);
        using (new PipeListener(name, new UserPipeCreator(new PipeFileLocator())))
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(socket));

        Assert.False(File.Exists(socket));
    }

    // Another program could decide who opens a pipe whose name it had first.
    [Fact]
    public void TheFirstPipeOfANameIsOurs()
    {
        var name = Guid.NewGuid().ToString("N");
        using (new NamedPipeServerStream(name, PipeDirection.InOut, 2))
            Assert.Throws<UnauthorizedAccessException>(() => new PipeListener(name, new UserPipeCreator(new PipeFileLocator())));

        using var listener = new PipeListener(name, new UserPipeCreator(new PipeFileLocator()));
        Assert.Null(listener.Accept(TimeSpan.Zero));
    }

    [Fact]
    public void APipeThatIsOpenToEverybodyIsNotJoined()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "A pipe has no access list there.");
        // For the analyzer.
        if (!OperatingSystem.IsWindows()) return;
        var name = Guid.NewGuid().ToString("N");
        var security = new PipeSecurity();
        security.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.WorldSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        using var theirs = NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 2, PipeTransmissionMode.Byte, PipeOptions.None, 0, 0, security);

        Assert.Throws<UnauthorizedAccessException>(() => new PipeListener(name, new UserPipeCreator(new PipeFileLocator())));
    }

    // Each loaded compiler has a name of its own, so the file of one that was killed is in nobody's way.
    [Fact]
    public void ASocketFileThatIsThereIsNotReplaced()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe is no file there.");
        var (files, name) = (new PipeFileLocator(), Guid.NewGuid().ToString("N"));
        File.WriteAllText(files.Locate(name)!, "");

        Assert.Throws<UnauthorizedAccessException>(() => new PipeListener(name, new UserPipeCreator(files)));

        Assert.True(File.Exists(files.Locate(name)));
        File.Delete(files.Locate(name)!);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentException>("name", () => new PipeListener("", new UserPipeCreator(new PipeFileLocator())));
        Assert.Throws<ArgumentNullException>("pipes", () => new PipeListener("name", null!));
        Assert.Throws<ArgumentNullException>("pipes", () => new PipeListenerFactory(null!));
        Assert.Throws<ArgumentException>("name", () => new UserPipeCreator(new PipeFileLocator()).Create("", first: true));
        var reader = new RequestReader(_world);
        var server = new RequestServer(reader, _world, _world, _world, _world, _world);
        Assert.Throws<ArgumentNullException>("messages", () => new RequestReader(null!));
        Assert.Throws<ArgumentNullException>("client", () => reader.Read(null!, default));
        Assert.Throws<ArgumentNullException>("requests", () => new RequestServer(null!, _world, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("writer", () => new RequestServer(reader, null!, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("rights", () => new RequestServer(reader, _world, null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("compiles", () => new RequestServer(reader, _world, _world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("guards", () => new RequestServer(reader, _world, _world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("edits", () => new RequestServer(reader, _world, _world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("client", () => server.Serve(null!, Start, Versions));
        Assert.Throws<ArgumentNullException>("start", () => server.Serve(Stream.Null, null!, Versions));
        Assert.Throws<ArgumentNullException>("versions", () => server.Serve(Stream.Null, Start, null!));
    }

    private bool Serve() => new RequestServer(new RequestReader(_world), _world, _world, _world, _world, _world).Serve(Stream.Null, Start, Versions);

    private sealed class KeepingPipes : IPipeCreator
    {
        public NamedPipeServerStream? Last { get; private set; }

        public NamedPipeServerStream Create(string name, bool first) => Last = new UserPipeCreator(new PipeFileLocator()).Create(name, first);
    }

    private sealed class World : IMessageReader, IMessageWriter, IClientRightsChecker, IServedCompileRunner, IProjectFilesGuardFactory, IProjectFilesGuard, IEditDropper
    {
        public string? Message { get; set; }
        public string? Verdict { get; set; }
        // How many messages its client takes.
        public int Takes { get; set; } = int.MaxValue;
        public List<TimeSpan> Limits { get; } = [];
        public ImmutableArray<string>? Lines { get; set; }
        public List<string> Did { get; } = [];

        public byte[]? Read(Stream stream, int longest, TimeSpan limit)
        {
            Limits.Add(limit);
            return (Limits.Count == 1 ? Message : Verdict) is { } message ? Encoding.UTF8.GetBytes(message) : null;
        }

        public bool HasOtherRights { get; set; }

        public bool Check(Stream client)
        {
            Assert.True(Limits.Count > 0, "Windows says who a client is only once it was read from.");
            return !HasOtherRights;
        }

        public void Drop() => Did.Add("drop");

        public bool Write(Stream stream, byte[] message, TimeSpan limit)
        {
            Did.Add(Encoding.UTF8.GetString(message));
            return Takes-- > 0;
        }

        public IProjectFilesGuard Create(LoadedCompilerStart start)
        {
            Assert.Same(Start, start);
            return this;
        }

        public void Check()
        {
        }

        public ImmutableArray<string>? Run(ImmutableArray<string> arguments, LoadedCompilerRequest request, IProjectFilesGuard guard)
        {
            Assert.Equal(Start.Arguments, arguments);
            Assert.Same(this, guard);
            Did.Add(request.WholeModule ? "compile whole" : "compile patch");
            return Lines;
        }
    }
}
