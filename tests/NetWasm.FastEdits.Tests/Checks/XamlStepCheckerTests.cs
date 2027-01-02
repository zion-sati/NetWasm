// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Tests.Rewriting;

namespace NetWasm.FastEdits.Tests.Checks;

public sealed class XamlStepCheckerTests : IXamlTaskRunner, IDisposable
{
    private static readonly AssemblyOutliner Outliner = new();
    private readonly TestFolder _folder = new();
    private readonly XamlStepChecker _checker;
    private Func<EmittedAssembly, EmittedAssembly> _step = TestStep.Run;
    private EmittedAssembly? _ran;

    public XamlStepCheckerTests() => _checker = new(new QuickRewriter(Outliner, new MethodReplacer()), this, Outliner);

    public void Dispose() => _folder.Dispose();

    EmittedAssembly IXamlTaskRunner.Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
    {
        _ran = source;
        return _step(source);
    }

    // An edit of the number, which the page has by now.
    private SessionState State(bool hasStep = true)
    {
        var first = Emit(1);
        var built = TestStep.Run(first);
        return new(null!, null!, built, new RewrittenAssemblyReader(Outliner).Read(first, built), hasStep ? new("", [], []) : null, null!, Emit(2));
    }

    private EmittedAssembly Emit(int number)
    {
        _folder.Write("a.cs", RewriterSource.Program.Replace("=> 41;", $"=> {number};", StringComparison.Ordinal));
        return TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/unsafe+", "/nowarn:CS0067", "a.cs"))));
    }

    [Fact]
    public void FindsNothingIfTheStepMakesTheSame()
    {
        var state = State();

        _checker.Check(state, TestContext.Current.CancellationToken);

        Assert.Same(state.Shown, _ran);
    }

    [Fact]
    public void FindsWhatTheStepMakesOtherwise()
    {
        _step = _ => TestStep.Run(Emit(3));

        Assert.Contains("CMain::Number", Assert.Throws<NoFastEditsException>(() => _checker.Check(State(), TestContext.Current.CancellationToken)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FindsAnotherDefinition()
    {
        _step = static source => source;

        Assert.EndsWith("the definitions.", Assert.Throws<NoFastEditsException>(() => _checker.Check(State(), TestContext.Current.CancellationToken)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AProjectWithoutTheStepNeedsNoCheck()
    {
        _checker.Check(State(hasStep: false), TestContext.Current.CancellationToken);

        Assert.Null(_ran);
    }

    [Fact]
    public void WhatTheTaskItselfMadeNeedsNoCheck()
    {
        var state = State();

        _checker.Check(state with { Shown = state.Last.Output }, TestContext.Current.CancellationToken);

        Assert.Null(_ran);
    }

    [Fact]
    public void NeedsAState()
    {
        Assert.Throws<ArgumentNullException>("state", () => _checker.Check(null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("state", static () => new EveryChecker([]).Check(null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("other", () => Outliner.Outline(Emit(1).Assembly, Emit(1).Symbols).FindDifference(null!));
    }

    [Fact]
    public void RunsOneCheckAfterTheOther()
    {
        var order = new List<int>();
        var state = State();

        new EveryChecker([new Recorder(order, 1), new Recorder(order, 2)]).Check(state, TestContext.Current.CancellationToken);

        Assert.Equal([1, 2], order);
    }

    private sealed class Recorder(List<int> order, int number) : IEditChecker
    {
        public void Check(SessionState state, CancellationToken cancellationToken) => order.Add(number);
    }
}
