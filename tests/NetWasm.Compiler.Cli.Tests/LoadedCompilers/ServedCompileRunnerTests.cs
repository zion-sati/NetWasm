// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.CompilerServices;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class ServedCompileRunnerTests
{
    private readonly Taker _taker = new();
    private readonly WorkAfterAnswer _work = new();
    private static readonly LoadedCompilerStart Start = new("name", "note", "server", ["-out:app.wasm", "App.dll"]);
    private static readonly LoadedCompilerRequest Whole = new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile) { WholeModule = true };

    [Theory]
    [InlineData(true, null, new[] { "-nologo", "-out:app.wasm", "App.dll" })]
    [InlineData(false, null, new[] { "-nologo", "-out:app.wasm", "App.dll", "-loadpatch+" })]
    [InlineData(false, "name", new[] { "-nologo", "-out:app.wasm", "App.dll", "-loadpatch+", "-edit:name" })]
    public void RunsTheCompileItWasStartedFor(bool wholeModule, string? edit, string[] expected)
    {
        var lines = Runner((arguments, console, _) =>
        {
            Assert.Equal(expected, arguments);
            console.WriteLine("one");
            return 0;
        }).Run(Start, Whole with { WholeModule = wholeModule, Edit = edit });

        Assert.Equal(["one"], lines!.Value);
    }

    // The asking nwc compiles it, and shows the errors.
    [Fact]
    public void AnEditThatFailsIsNotServed()
    {
        Assert.Null(Runner(static (_, _, compile) => Leaves(compile, () => 1)).Run(Start, Whole));
        Assert.Null(Runner(static (_, _, compile) => Leaves(compile, () => throw new FullCompileNeededException())).Run(Start, Whole));
        Assert.Null(Runner(static (_, _, compile) => Leaves(compile, () => throw new CompilerException(new(DiagnosticCode.HostFailure, "error")))).Run(Start, Whole));

        // Nothing of it is written after the files of the asking nwc.
        Assert.Empty(_work.Steps);
    }

    // The compile finds what is held, once, and leaves its work for after the answer.
    [Fact]
    public void HandsOnWhatIsHeld()
    {
        _taker.Held = (HeldCompile)RuntimeHelpers.GetUninitializedObject(typeof(HeldCompile));
        List<HeldCompile?> found = [];
        var runner = Runner((_, _, compile) => Leaves(compile, () =>
        {
            found.Add(compile.Held);
            return 0;
        }));

        runner.Run(Start, Whole);
        runner.Run(Start, Whole);

        Assert.Equal([_taker.Held, null], found);
        Assert.Equal(2, _work.Steps.Count);
    }

    // It must not write another file, so it ends.
    [Fact]
    public void EndsOnceTheProjectIsNotItsOwn() => Assert.Throws<LoadedCompilerReplacedException>(() => Runner(static (_, _, compile) =>
    {
        compile.Guard.Check();
        return 0;
    }).Run(Start, Whole));

    // With the services of a new nwc, whose files the guard keeps.
    [Fact]
    public void RunsNwcsOwnCommandLine()
    {
        var console = new RecordingConsole();
        var guard = new ProjectFilesGuard(new NoteGoneCondition("note", "name", new None()));

        Assert.Equal(0, ServedCompileComposition.Run(["-nologo", "-help"], console, new(guard, null, _work)));

        Assert.NotEmpty(console.Lines);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("notes", () => new ServedCompileRunner(null!, _taker, _work, static (_, _, _) => 0));
        Assert.Throws<ArgumentNullException>("held", () => new ServedCompileRunner(new None(), null!, _work, static (_, _, _) => 0));
        Assert.Throws<ArgumentNullException>("work", () => new ServedCompileRunner(new None(), _taker, null!, static (_, _, _) => 0));
        Assert.Throws<ArgumentNullException>("compile", () => new ServedCompileRunner(new None(), _taker, _work, null!));
        Assert.Throws<ArgumentNullException>("start", () => Runner(static (_, _, _) => 0).Run(null!, Whole));
        Assert.Throws<ArgumentNullException>("request", () => Runner(static (_, _, _) => 0).Run(Start, null!));
    }

    private static int Leaves(ServedCompile compile, Func<int> result)
    {
        compile.Work.Steps.Enqueue(static () => { });
        return result();
    }

    private ServedCompileRunner Runner(Func<string[], IConsole, ServedCompile, int> compile) => new(new None(), _taker, _work, compile);

    private sealed class Taker : IHeldCompileTaker
    {
        private bool _isTaken;

        public HeldCompile? Held { get; set; }

        public HeldCompile? Take()
        {
            var held = _isTaken ? null : Held;
            _isTaken = true;
            return held;
        }
    }

    private sealed class None : ILoadedCompilerNoteReader
    {
        public LoadedCompilerNote? Read(string path) => null;
    }
}
