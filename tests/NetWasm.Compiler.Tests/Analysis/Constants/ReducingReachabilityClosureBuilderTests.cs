// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class ReducingReachabilityClosureBuilderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RebuildsWithRewrittenBodiesUntilThereAreNoChanges(bool suppliedState)
    {
        var body = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(body);
        var roots = new ReachabilityRoots([], [], [body.Method.Definition.Key]);
        var rewritten = ImmutableDictionary<string, CilMethodBody>.Empty.Add(body.Method.CanonicalName, body.Body);
        var inner = new RecordingBuilder(program);
        var reducer = new QueueReducer([rewritten, ImmutableDictionary<string, CilMethodBody>.Empty]);
        var steps = new RecordingAnalysisSteps();
        var memory = new CountingMemoryReleaser();
        var builder = AsBuilder(new ReducingReachabilityClosureBuilder(inner, reducer, steps, memory, UntrackedRounds.Instance, UncheckedSettledProgram.Instance));

        Assert.Same(program, builder.Build(null, [new("entry", body.Method.Definition.Key)],
            suppliedState ? roots : null, suppliedState ? rewritten : null));
        Assert.Equal(2, inner.Inputs.Count);
        if (suppliedState)
            Assert.Same(rewritten, inner.Inputs[0]);
        else
            Assert.Empty(inner.Inputs[0]);
        Assert.Same(body.Body, inner.Inputs[1][body.Method.CanonicalName]);
        Assert.All(inner.Roots, value => Assert.Same(suppliedState ? roots : ReachabilityRoots.Empty, value));
        Assert.Equal(2, reducer.Calls);
        // Each round's closure and reduction is a step of the diagnostic log's account.
        Assert.Equal(["closure 1", "reduction 1", "closure 2", "reduction 2"], steps.Steps);
        // The collector's committed memory goes back before each rebuilt closure.
        Assert.Equal(1, memory.Releases);
    }

    // A settled program that does not stand is built again from the same bodies.
    [Fact]
    public void BuildsASettledProgramAgainUntilItStands()
    {
        var body = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(body);
        var nothing = ImmutableDictionary<string, CilMethodBody>.Empty;
        var inner = new RecordingBuilder(program);
        var memory = new CountingMemoryReleaser();
        var settled = new QueueChecker([false, true]);

        Assert.Same(program, AsBuilder(new ReducingReachabilityClosureBuilder(inner, new QueueReducer([nothing, nothing]),
            UnrecordedAnalysisSteps.Instance, memory, UntrackedRounds.Instance, settled)).Build(null, [new("entry", body.Method.Definition.Key)]));

        Assert.Equal([nothing, nothing], inner.Inputs);
        Assert.Equal([(program, ReachabilityRoots.Empty), (program, ReachabilityRoots.Empty)], settled.Checked);
        Assert.Equal(1, memory.Releases);
    }

    // The next closure gives a cut instance its cut body again, so a rewrite of one would repeat every round.
    [Fact]
    public void RejectsARewriteOfTheGenericCycleCutoffsBody()
    {
        var body = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(body);
        var cut = body.Body with { GenericRecursion = new("M<List<List<int>>>", "aborted") };
        var inner = new RecordingBuilder(program);
        var reducer = new QueueReducer([ImmutableDictionary<string, CilMethodBody>.Empty.Add(body.Method.CanonicalName, cut)]);
        var builder = AsBuilder(new ReducingReachabilityClosureBuilder(inner, reducer, UnrecordedAnalysisSteps.Instance,
            new CountingMemoryReleaser(), UntrackedRounds.Instance, UncheckedSettledProgram.Instance));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            builder.Build(null, [new("entry", body.Method.Definition.Key)]));
        Assert.Contains("M<List<List<int>>>", exception.Message);
        Assert.Single(inner.Inputs);
    }

    [Fact]
    public void RejectsMissingInputsBeforeBuildingOrReducing()
    {
        var program = ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed());
        var inner = new RecordingBuilder(program);
        var reducer = new QueueReducer([]);
        var steps = UnrecordedAnalysisSteps.Instance;
        var memory = new CountingMemoryReleaser();
        Assert.Throws<ArgumentNullException>(() =>
            new ReducingReachabilityClosureBuilder(null!, reducer, steps, memory, UntrackedRounds.Instance, UncheckedSettledProgram.Instance));
        Assert.Throws<ArgumentNullException>(() =>
            new ReducingReachabilityClosureBuilder(inner, null!, steps, memory, UntrackedRounds.Instance, UncheckedSettledProgram.Instance));
        var builder = AsBuilder(new ReducingReachabilityClosureBuilder(inner, reducer, steps, memory, UntrackedRounds.Instance, UncheckedSettledProgram.Instance));

        Assert.Throws<ArgumentNullException>(() => builder.Build(null, null!));
        Assert.Empty(inner.Inputs);
        Assert.Equal(0, reducer.Calls);
    }

    private static IReachabilityClosureBuilder AsBuilder(IReachabilityClosureBuilder builder) => builder;

    private sealed class RecordingBuilder(ReachableProgram program) : IReachabilityClosureBuilder
    {
        public List<ImmutableDictionary<string, CilMethodBody>> Inputs { get; } = [];
        public List<ReachabilityRoots?> Roots { get; } = [];
        public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> exports,
            ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
        {
            Assert.Single(exports);
            Inputs.Add(Assert.IsType<ImmutableDictionary<string, CilMethodBody>>(rewrittenBodies));
            Roots.Add(roots);
            return program;
        }
    }

    private sealed class QueueReducer(IEnumerable<ImmutableDictionary<string, CilMethodBody>> results) : IReachableProgramReducer
    {
        private readonly Queue<ImmutableDictionary<string, CilMethodBody>> _results = new(results);
        public int Calls { get; private set; }
        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Calls++;
            return _results.Dequeue();
        }
    }

    private sealed class QueueChecker(IEnumerable<bool> answers) : ISettledProgramChecker
    {
        private readonly Queue<bool> _answers = new(answers);

        public List<(ReachableProgram Program, ReachabilityRoots Roots)> Checked { get; } = [];

        public bool Check(ReachableProgram program, ReachabilityRoots roots)
        {
            Checked.Add((program, roots));
            return _answers.Dequeue();
        }
    }

    private sealed class CountingMemoryReleaser : NetWasm.Compiler.Diagnostics.ICompilerMemoryReleaser
    {
        public int Releases { get; private set; }

        public void Release() => Releases++;
    }
}
