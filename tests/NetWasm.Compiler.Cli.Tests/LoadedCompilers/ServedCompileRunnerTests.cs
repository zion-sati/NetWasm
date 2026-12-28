// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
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
    private readonly HeldCompileSlot _slot = new();
    private readonly WorkAfterAnswer _work = new();
    private static readonly ImmutableArray<string> Arguments = ["-out:app.wasm", "App.dll"];
    private static readonly LoadedCompilerStart Start = new("name", "note", "server", new("nwc", [], "", ""), Arguments);
    private readonly IProjectFilesGuard _guard = new NoteGuardFactory(new None()).Create(Start);
    private static readonly LoadedCompilerRequest Whole = new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile) { WholeModule = true };

    [Theory]
    [InlineData(true, null, new[] { "-nologo", "-out:app.wasm", "App.dll" })]
    [InlineData(false, null, new[] { "-nologo", "-out:app.wasm", "App.dll", "-loadpatch+" })]
    [InlineData(false, "name", new[] { "-nologo", "-out:app.wasm", "App.dll", "-loadpatch+", "-edit:name" })]
    public void RunsTheCompileItWasStartedFor(bool wholeModule, string? edit, string[] expected)
    {
        var lines = new ServedCompileRunner(_taker, _slot, _work, (arguments, guard, compile) =>
        {
            Assert.Equal(expected, arguments);
            Assert.Same(_guard, guard);
            Assert.Equal(edit is null, compile.ReportsProgress);
            return new(0, ["one"]);
        }).Run(Arguments, Whole with { WholeModule = wholeModule, Edit = edit }, _guard);

        Assert.Equal(["one"], lines!.Value);
    }

    // The asking nwc or a build compiles it, and shows the errors.
    [Fact]
    public void AnEditThatFailsIsNotServed()
    {
        Assert.Null(Runner(static (_, _, compile) => Leaves(compile, () => 1)).Run(Arguments, Whole, _guard));
        Assert.Null(Runner(static (_, _, compile) => Leaves(compile, () => throw new FullCompileNeededException())).Run(Arguments, Whole, _guard));
        Assert.Null(Runner(static (_, _, compile) => Leaves(compile, () => throw new CompilerException(new(DiagnosticCode.HostFailure, "error")))).Run(Arguments, Whole, _guard));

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

        runner.Run(Arguments, Whole, _guard);
        runner.Run(Arguments, Whole, _guard);

        Assert.Equal([_taker.Held, null], found);
        Assert.Equal(2, _work.Steps.Count);
    }

    // It must not write another file, so it ends.
    [Fact]
    public void EndsOnceTheProjectIsNotItsOwn() => Assert.Throws<LoadedCompilerReplacedException>(() => Runner(static (_, guard, _) =>
    {
        guard.Check();
        return 0;
    }).Run(Arguments, Whole, _guard));

    // With the services of a new nwc, whose files the guard keeps.
    [Fact]
    public void RunsNwcsOwnCommandLine()
    {
        var console = new RecordingConsole();

        Assert.Equal(0, ServedCompileComposition.Run(["-nologo", "-help"], console, _guard, new(null, _slot, _work)));

        Assert.NotEmpty(console.Lines);
        Assert.Equal(console.Lines, ServedCompileComposition.RunAlone(["-nologo", "-help"], _guard, new(null, _slot, _work)).Lines);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("notes", () => new NoteGuardFactory(null!));
        Assert.Throws<ArgumentNullException>("held", () => new ServedCompileRunner(null!, _slot, _work, static (_, _, _) => new(0, [])));
        Assert.Throws<ArgumentNullException>("slot", () => new ServedCompileRunner(_taker, null!, _work, static (_, _, _) => new(0, [])));
        Assert.Throws<ArgumentNullException>("work", () => new ServedCompileRunner(_taker, _slot, null!, static (_, _, _) => new(0, [])));
        Assert.Throws<ArgumentNullException>("compile", () => new ServedCompileRunner(_taker, _slot, _work, null!));
        Assert.Throws<ArgumentNullException>("start", () => new NoteGuardFactory(new None()).Create(null!));
        Assert.Throws<ArgumentNullException>("guard", () => Runner(static (_, _, _) => 0).Run(Arguments, Whole, null!));
        Assert.Throws<ArgumentNullException>("request", () => Runner(static (_, _, _) => 0).Run(Arguments, null!, _guard));
    }

    private static int Leaves(ServedCompile compile, Func<int> result)
    {
        compile.Work.Steps.Enqueue(static () => { });
        return result();
    }

    private ServedCompileRunner Runner(Func<string[], IProjectFilesGuard, ServedCompile, int> compile) =>
        new(_taker, _slot, _work, (arguments, guard, served) => new(compile(arguments, guard, served), []));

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
