// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Contradictions;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ConstantArgumentProgramReducerStepTests
{
    // Body 0 is open, body 1 is specialized once, body 2 only throws (a generic cycle's cut), body 3 has no caller and
    // body 4 has nothing to specialize.
    [Fact]
    public void SpecializesEachClosedMethodItsCallersPassSomethingUntilNoneChanges()
    {
        var bodies = Enumerable.Range(1, 5).Select(token => Echo(token)).ToArray();
        bodies[2] = Built(bodies[2].Method, bodies[2].Body with { GenericRecursion = new GenericRecursionCut("cut", "cut") });
        var program = Program(bodies);
        var steps = new Steps(bodies[0].Method, bodies[1].Method, bodies[3].Method, bodies[4].Method);
        var reducer = Reducer(steps);

        var result = reducer.Reduce(program, ReachabilityRoots.Empty);

        var changed = Assert.Single(result);
        Assert.Equal(bodies[1].Method.CanonicalName, changed.Key);
        Assert.Same(steps.Specialization.Body, changed.Value);
        Assert.Equal([bodies[1].Method.CanonicalName], steps.Recorded);
        Assert.Equal(2, steps.Verified);
        Assert.Equal(1, steps.Reread);
    }

    // The next round's program tells whether the call is still there after what was specialized before it was found.
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ACallNoSpecializationSawIsToldOnlyOfTheProgramTheReductionBeganWith(int check, bool told)
    {
        ManagedMethodBody[] bodies = [Echo(1), Echo(2), Echo(3), Echo(4)];
        var steps = new Steps(bodies[0].Method, bodies[1].Method, bodies[2].Method, bodies[3].Method) { BrokenAt = check };
        var program = Program(bodies);

        var result = Reducer(steps).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(told ? [] : [bodies[1].Method.CanonicalName], result.Keys);
        Assert.Equal(told ? ["a call it did not see"] : [], _contradictions.Found);
    }

    // What was found after a specialization is told of in the rounds after it, for as long as the call may still be there.
    [Fact]
    public void ACallFoundAfterASpecializationIsToldOfUntilItIsSettled()
    {
        ManagedMethodBody[] bodies = [Echo(1), Echo(2), Echo(3), Echo(4)];
        var steps = new Steps(bodies[0].Method, bodies[1].Method, bodies[2].Method, bodies[3].Method) { BrokenAt = 2 };
        var program = Program(bodies);
        var reducer = Reducer(steps);
        Assert.Single(reducer.Reduce(program, ReachabilityRoots.Empty));
        Assert.Empty(_contradictions.Found);

        Assert.Empty(reducer.Reduce(program, ReachabilityRoots.Empty));
        Assert.Empty(reducer.Reduce(program, ReachabilityRoots.Empty));
        Assert.Equal([Broken.Text, Broken.Text], _contradictions.Found);

        steps.Unsettled = false;
        reducer.Reduce(program, ReachabilityRoots.Empty);
        reducer.Reduce(program, ReachabilityRoots.Empty);
        Assert.Equal(2, _contradictions.Found.Count);
        Assert.Equal([0, 1, 1, 1, 0], steps.Earlier);
    }

    [Fact]
    public void AMethodWhoseSpecializationWasTakenBackGetsNoOther()
    {
        ManagedMethodBody[] bodies = [Echo(1), Echo(2), Echo(3), Echo(4)];
        _reliances.Withdrawn.Add(bodies[1].Method.CanonicalName);

        Assert.Empty(Reducer(new(bodies[0].Method, bodies[1].Method, bodies[2].Method, bodies[3].Method)).Reduce(Program(bodies), ReachabilityRoots.Empty));
    }

    [Fact]
    public void RejectsMissingStepsAndInputs()
    {
        var s = new Steps(Static(1), Static(2), Static(3), Static(4));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(null!, s, s, s, s, s, s, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, null!, s, s, s, s, s, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, null!, s, s, s, s, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, null!, s, s, s, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, null!, s, s, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, null!, s, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, null!, s, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, null!, _contradictions, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, null!, s, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, _contradictions, null!, s, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, _contradictions, s, null!, s, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, _contradictions, s, s, null!, _reliances));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, _contradictions, s, s, s, null!));
        var reducer = Reducer(s);
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(ConstantArgumentProgramReducerTests.Program(Echo(1)), null!));
    }

    private static ReachableProgram Program(ManagedMethodBody[] bodies) => new(null,
        bodies.ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private static readonly BrokenReliance Broken = new("callee", 0, [], ImmutableDictionary<string, ImmutableHashSet<string>>.Empty, "a call it did not see");

    private readonly RecordingContradictions _contradictions = new();
    private readonly ConstantReliances _reliances = new();

    private ConstantArgumentProgramReducer Reducer(Steps s) =>
        new(s, s, s, s, s, s, s, s, _contradictions, s, s, s, _reliances);

    private sealed class Steps(MethodInstanceModel opened, MethodInstanceModel specialized, MethodInstanceModel uncalled,
        MethodInstanceModel unchanged) : ICallArgumentConstantCollector,
        INonNullReturnFinder, ICallReachResolver, IOpenMethodFinder, IUnseenSiteOpener, IParameterInputSolver,
        IBrokenRelianceFinder, IUnsettledRelianceFinder, IConstantRelianceRecorder, IConstantArgumentSpecializer, IRewrittenCallReader
    {
        private bool _specialized;
        private int _uncalled;

        public ConstantSpecialization Specialization { get; } = new(Echo(9).Body, []);
        public List<string> Recorded { get; } = [];
        public int Verified { get; private set; }
        public int BrokenAt { get; init; }
        public List<int> Earlier { get; } = [];
        public bool Unsettled { get; set; } = true;
        public int Reread { get; private set; }

        public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull) => [];

        public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
            NonNullCalls.None;

        public int[]?[] Resolve(CallReach reach, ImmutableArray<ConstantCallEvaluation> calls) => [];

        public bool[] Find(ReachableProgram program, ReachabilityRoots roots, ManagedMethodBody[] bodies,
            DispatchCallSiteModel[] distinctSites, MethodPlaces places) => new bool[bodies.Length];

        public bool[] Open(bool[] boundary, ImmutableArray<ConstantCallEvaluation>[] calls,
            ProgramDictionary<string, DispatchCallSiteModel> sites, ILookup<string, DispatchCallSiteModel> declarations,
            MethodPlaces places)
        {
            var open = new bool[boundary.Length];
            open[places.Of(opened)] = true;
            _uncalled = places.Of(uncalled);
            return open;
        }

        // Every method a call reaches is passed something.
        public HashSet<ScalarConstant>?[]?[] Solve(ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] reached, bool[] open) =>
            [.. Enumerable.Range(0, calls.Length).Select(position => position == _uncalled ? null : Array.Empty<HashSet<ScalarConstant>?>())];

        public ImmutableArray<BrokenReliance> Find(Dictionary<string, HashSet<ScalarConstant>?[]> relied, ManagedMethodBody[] bodies, bool[] open,
            HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets) =>
            ++Verified == BrokenAt ? [Broken] : [];

        public ImmutableArray<BrokenReliance> Find(ImmutableArray<BrokenReliance> earlier,
            Dictionary<string, HashSet<ScalarConstant>?[]> relied, ManagedMethodBody[] bodies, bool[] open,
            HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets)
        {
            Earlier.Add(earlier.Length);
            return Unsettled ? earlier : [];
        }

        public void Record(Dictionary<string, HashSet<ScalarConstant>?[]> relied, string method, HashSet<ScalarConstant>?[] values) =>
            Recorded.Add(method);

        public ConstantSpecialization? Specialize(ManagedMethodBody method, HashSet<ScalarConstant>?[] inputs)
        {
            var name = method.Method.CanonicalName;
            Assert.Contains(name, new[] { specialized.CanonicalName, unchanged.CanonicalName });
            if (name != specialized.CanonicalName || _specialized) return null;
            _specialized = true;
            return Specialization;
        }

        public MethodCalls Read(MethodCalls started, CilMethodBody rewritten, CallReach reach, NonNullCalls nonNull)
        {
            Reread++;
            Assert.Same(Specialization.Body, rewritten);
            return started;
        }
    }
}
