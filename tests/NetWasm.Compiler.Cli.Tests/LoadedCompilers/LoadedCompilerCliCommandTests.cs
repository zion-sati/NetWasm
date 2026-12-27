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
            "serve", "conditions", "inputs", "compile", "release", "ahead",
            "serve", "conditions", "inputs", "compile", "release", "ahead",
            "look", "ahead",
            "serve", "conditions", "inputs", "compile", "release", "ahead",
            "look", "closed",
        ], _world.Did);
        Assert.Equal(["note"], _files.Deletes);
    }

    [Fact]
    public void ARequestCanEndIt()
    {
        _world.Clients = new([true]);
        _world.Stays = false;
        _world.Note = new("ffffffffffffffffffffffffffffffff", new(1, default, "nwc"));

        Assert.Equal(0, Run());

        Assert.Equal(["listen", "conditions", "ahead", "serve", "closed"], _world.Did);
        // Another has the project now.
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

        Assert.Equal(["listen", "conditions", "ahead", "serve", "closed"], _world.Did);
        Assert.Equal(["note"], _files.Deletes);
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
        Assert.Throws<ArgumentNullException>("input", () => new LoadedCompilerCliCommand(null!, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("arguments", () => new LoadedCompilerCliCommand(input, null!, _world, _world, _world, _world.Work, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("versions", () => new LoadedCompilerCliCommand(input, arguments, null!, _world, _world, _world.Work, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("listeners", () => new LoadedCompilerCliCommand(input, arguments, _world, null!, _world, _world.Work, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("requests", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, null!, _world.Work, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("work", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, null!, _world, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("ahead", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, null!, _world, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("memory", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, null!, _world, _world, _files));
        Assert.Throws<ArgumentNullException>("endings", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, null!, _world, _files));
        Assert.Throws<ArgumentNullException>("notes", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, null!, _files));
        Assert.Throws<ArgumentNullException>("files", () => new LoadedCompilerCliCommand(input, arguments, _world, _world, _world, _world.Work, _world, _world, _world, _world, null!));
    }

    public void Dispose() => _world.Dispose();

    private int Run() => Command(JsonSerializer.Serialize(Start, LoadedCompilerStartJsonContext.Default.LoadedCompilerStart))
        .Run(NwcTestArguments.Read(new HashSet<string>()));

    private LoadedCompilerCliCommand Command(string input) => new(() => new StringReader(input),
        new NwcArgumentReader(new NwcResponseFileReader(new InMemoryTextFiles())), _world, _world, _world, _world.Work, _world, _world, _world, _world, _files);

    private sealed class World : ILoadedCompilerVersionReader, IConnectionListenerFactory, IConnectionListener, IRequestServer, IEndingConditionFactory,
        IEndingCondition, ILoadedCompilerNoteReader, IAheadReader, IUnusedMemoryReleaser
    {
        public Queue<bool> Clients { get; set; } = [];
        public Queue<bool> Ends { get; set; } = [];
        public bool Stays { get; set; } = true;
        public Exception? Fails { get; set; }
        public Action? WhenServed { get; set; }
        public LoadedCompilerNote? Note { get; set; }
        public List<string> Did { get; } = [];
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

        LoadedCompilerNote? ILoadedCompilerNoteReader.Read(string path) => Note;

        public void Dispose() => Did.Add("closed");
    }
}
