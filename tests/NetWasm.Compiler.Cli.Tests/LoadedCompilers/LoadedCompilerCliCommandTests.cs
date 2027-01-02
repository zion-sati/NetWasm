// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LoadedCompilerCliCommandTests : IDisposable
{
    private const string Name = "0123456789abcdef0123456789abcdef";
    private static readonly LoadedCompilerStart Start = new(Name, "note", "server", new("/tools/nwc", [], "/tools", "/project"), ["-out:app.wasm", "App.dll"]);
    private readonly World _world = new();
    private readonly RecordingFiles _files = new();

    [Fact]
    public void AnswersUntilSomethingEndsIt()
    {
        // Two requests, a look at which nothing holds, another request, and one at which it ends. What an answer leaves to do is
        // done before the next client, in its order, and what the next edit needs is read after it.
        _world.Clients = new([true, true, false, true, false]);
        _world.Ends = new([false, true]);
        _world.Note = new(Name, new(1, default, "nwc"));

        Assert.Equal(0, Run());

        Assert.Equal(
        [
            "listen", "conditions", "ahead",
            "serve", "conditions", "inputs", "compile", "release", "ahead", "size",
            "serve", "conditions", "inputs", "compile", "release", "ahead", "size",
            "look", "ahead",
            "serve", "conditions", "inputs", "compile", "release", "ahead", "size",
            "look", "closed", "size",
        ], _world.Did);
        Assert.Equal(["note"], _files.Deletes);
        Assert.Equal(["it had no edit"], _world.Reasons);
    }

    // The user ended it, or has another one.
    [Theory]
    [InlineData(Name, null)]
    [InlineData("ffffffffffffffffffffffffffffffff", "it had no edit")]
    public void OneThatNobodyMissesLeavesNoReason(string noted, string? reason)
    {
        _world.Clients = new([false]);
        _world.Ends = new([true]);
        _world.Reason = reason;
        _world.Note = new(noted, new(1, default, "nwc"));

        Assert.Equal(0, Run());

        Assert.Empty(_world.Reasons);
    }

    // Another has the project now, or it was cleaned.
    [Theory]
    [InlineData("ffffffffffffffffffffffffffffffff")]
    [InlineData(null)]
    public void ARequestCanEndIt(string? noted)
    {
        _world.Clients = new([true]);
        _world.Stays = false;
        _world.Note = noted is null ? null : new(noted, new(1, default, "nwc"));

        Assert.Equal(0, Run());

        Assert.Equal(["listen", "conditions", "ahead", "serve", "closed"], _world.Did);
        Assert.Empty(_files.Deletes);
    }

    // The pipe's name is another program's, for example. Without the note a waiting nwc would think that another build took it.
    [Fact]
    public void AnErrorEndsItAndLeavesItsNote()
    {
        _world.Clients = new();
        _world.Note = new(Name, new(1, default, "nwc"));

        Assert.Throws<InvalidOperationException>(() => Run());

        Assert.Equal(["listen", "conditions", "ahead", "closed"], _world.Did);
        Assert.Empty(_files.Deletes);
        // Whole, as nobody reads what it prints.
        var reason = Assert.Single(_world.Reasons);
        Assert.StartsWith("it failed with System.InvalidOperationException: ", reason, StringComparison.Ordinal);
        Assert.Contains("   at ", reason, StringComparison.Ordinal);
    }

    // The page has the edit already.
    [Fact]
    public void WorkThatFailsAfterAnAnswerEndsItWithAReason()
    {
        _world.Clients = new([true]);
        _world.Note = new(Name, new(1, default, "nwc"));
        _world.WhenServed = () => _world.Work.Steps.Enqueue(static () => throw new InsufficientMemoryException("no room"));

        Assert.Throws<InsufficientMemoryException>(() => Run());

        Assert.Equal(["listen", "conditions", "ahead", "serve", "conditions", "closed"], _world.Did);
        Assert.StartsWith("it failed with System.InsufficientMemoryException: no room", Assert.Single(_world.Reasons), StringComparison.Ordinal);
        Assert.Empty(_files.Deletes);
    }

    // .NET ends the process then, and no code of the command runs any more.
    [Fact]
    public void AFailureOnAnotherThreadIsTold()
    {
        _world.Clients = new([true]);
        _world.Stays = false;
        _world.Note = new(Name, new(1, default, "nwc"));
        _world.WhenServed = () => _world.Watches!(new InvalidOperationException("elsewhere"));

        Assert.Equal(0, Run());

        Assert.StartsWith("it failed with System.InvalidOperationException: elsewhere", Assert.Single(_world.Reasons), StringComparison.Ordinal);
        Assert.Null(_world.Watches);
    }

    // Another build took the project over in the middle of a compile, which told it so.
    [Fact]
    public void AnErrorAfterATakeoverIsNobodys()
    {
        _world.Clients = new([true]);
        _world.Fails = new LoadedCompilerReplacedException();

        Assert.Throws<LoadedCompilerReplacedException>(() => Run());

        Assert.Empty(_world.Reasons);
    }

    // Whoever waits for the answer has it before the note is gone.
    [Fact]
    public void ARequestIsAnsweredBeforeItsNoteIsDeleted()
    {
        _world.Clients = new([true]);
        _world.Stays = false;
        _world.Note = new(Name, new(1, default, "nwc"));
        _world.WhenServed = () => Assert.Empty(_files.Deletes);

        Assert.Equal(0, Run());

        Assert.Equal(["listen", "conditions", "ahead", "serve", "closed", "size"], _world.Did);
        Assert.Equal(["note"], _files.Deletes);
        // Whoever asked has it.
        Assert.Empty(_world.Reasons);
    }

    // Cleaned, or taken away by a build with other rights.
    [Fact]
    public void WithoutItsNoteThereIsNothingToDelete()
    {
        _world.Clients = new([true]);
        _world.Stays = false;

        Assert.Equal(0, Run());

        Assert.Empty(_files.Deletes);
    }

    // As one that a stack overflow or the system ends in the middle of a compile.
    [Fact]
    public void OneThatRunsOutOfMemoryLeavesItsNote()
    {
        _world.Clients = new([true]);
        _world.Note = new(Name, new(1, default, "nwc"));
        _world.Fails = new InsufficientMemoryException();

        Assert.ThrowsAny<OutOfMemoryException>(() => Run());

        Assert.Equal(["listen", "conditions", "ahead", "serve", "closed"], _world.Did);
        Assert.Empty(_files.Deletes);
        Assert.Single(_world.Reasons);
    }

    [Fact]
    public void WithoutWhatItNeedsItDoesNotStay()
    {
        Assert.Equal(1, Command("null").Run(NwcTestArguments.Read(new HashSet<string>())));

        Assert.Empty(_world.Did);
    }

    [Fact]
    public void IsACommandOfItsOwn()
    {
        Assert.Equal("stay", Command("").Name);
        Assert.Empty(Command("").Options);
        var arguments = new NwcArgumentReader(new NwcResponseFileReader(new InMemoryTextFiles()));
        Func<TextReader> input = static () => TextReader.Null;
        Assert.Throws<ArgumentNullException>("input", () => new LoadedCompilerCliCommand(null!, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("arguments", () => new LoadedCompilerCliCommand(input, null!, _world, _world, _world, _world.Work, _world, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("versions", () => new LoadedCompilerCliCommand(input, arguments, null!, _world, _world, _world.Work, _world, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("listeners", () => new LoadedCompilerCliCommand(input, arguments, _world, null!, _world, _world.Work, _world, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("requests", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, null!, _world.Work, _world, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("work", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, null!, _world, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("ahead", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, null!, _world, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("memory", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, null!, _world, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("last", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, null!, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("endings", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, null!, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("notes", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, null!, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("reasons", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, _world, null!, _world, _files));
        Assert.Throws<ArgumentNullException>("failures", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, _world, _world, null!, _files));
        Assert.Throws<ArgumentNullException>("files", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, _world, _world, _world, null!));
    }

    public void Dispose() => _world.Dispose();

    private int Run() => Command(JsonSerializer.Serialize(Start, LoadedCompilerStartJsonContext.Default.LoadedCompilerStart))
        .Run(NwcTestArguments.Read(new HashSet<string>()));

    private LoadedCompilerCliCommand Command(string input) => new(() => new StringReader(input),
        new NwcArgumentReader(new NwcResponseFileReader(new InMemoryTextFiles())), _world, _world, _world, _world.Work, _world, _world, _world, _world, _world, _world, _world, _files);

    private sealed class World : ILoadedCompilerVersionReader, IConnectionListenerFactory, IConnectionListener, IRequestServer, IEndingConditionFactory,
        IEndingCondition, ILoadedCompilerNoteReader, IAheadReader, IUnusedMemoryReleaser, ILastMemoryWriter, IEndReasonWriter, IUnhandledFailureWatcher
    {
        public Queue<bool> Clients { get; set; } = [];
        public Queue<bool> Ends { get; set; } = [];
        public bool Stays { get; set; } = true;
        public Exception? Fails { get; set; }
        public Action? WhenServed { get; set; }
        public LoadedCompilerNote? Note { get; set; }
        public List<string> Did { get; } = [];
        public List<string> Reasons { get; } = [];
        public string? Reason { get; set; } = "it had no edit";
        public WorkAfterAnswer Work { get; } = new();

        public LoadedCompilerVersions Read(CompilerProgram program, NwcArguments arguments) => new(program.Path, string.Join(' ', arguments.Inputs), "");

        IConnectionListener IConnectionListenerFactory.Create(string name)
        {
            Assert.Equal(Name, name);
            Did.Add("listen");
            return this;
        }

        public Stream? Accept(TimeSpan limit) => Clients.Dequeue() ? new MemoryStream() : null;

        public bool Serve(Stream client, LoadedCompilerStart start, LoadedCompilerVersions versions)
        {
            Assert.Equal(new("/tools/nwc", "App.dll", ""), versions);
            Did.Add("serve");
            WhenServed?.Invoke();
            if (Fails is not null) throw Fails;
            if (Stays)
            {
                Work.Steps.Enqueue(() => Did.Add("inputs"));
                Work.Steps.Enqueue(() => Did.Add("compile"));
            }
            return Stays;
        }

        ImmutableArray<IEndingCondition> IEndingConditionFactory.Create(LoadedCompilerStart start)
        {
            Did.Add("conditions");
            return [this];
        }

        public bool Holds()
        {
            Did.Add("look");
            return Ends.Dequeue();
        }

        void IAheadReader.Read(NwcArguments arguments)
        {
            Assert.Equal(["App.dll"], arguments.Inputs);
            Did.Add("ahead");
        }

        public void Release() => Did.Add("release");

        void ILastMemoryWriter.Write(string notePath)
        {
            Assert.Equal("note", notePath);
            Did.Add("size");
        }

        void IEndReasonWriter.Write(string notePath, string reason)
        {
            Assert.Equal("note", notePath);
            Reasons.Add(reason);
        }

        public Action<Exception>? Watches { get; private set; }

        IDisposable IUnhandledFailureWatcher.Watch(Action<Exception> fails)
        {
            Watches = fails;
            return new Watch(this);
        }

        private sealed class Watch(World world) : IDisposable
        {
            public void Dispose() => world.Watches = null;
        }

        LoadedCompilerNote? ILoadedCompilerNoteReader.Read(string path) => Note;

        public void Dispose() => Did.Add("closed");
    }
}
