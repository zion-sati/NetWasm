// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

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
        var program = new ReachableProgram(null,
            bodies.ToImmutableDictionary(static body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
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

    [Fact]
    public void RejectsMissingStepsAndInputs()
    {
        var s = new Steps(Static(1), Static(2), Static(3), Static(4));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(null!, s, s, s, s, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, null!, s, s, s, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, null!, s, s, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, null!, s, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, null!, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, null!, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, null!, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, s, null!));
        var reducer = Reducer(s);
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(ConstantArgumentProgramReducerTests.Program(Echo(1)), null!));
    }

    private static ConstantArgumentProgramReducer Reducer(Steps s) =>
        new ConstantArgumentProgramReducer(s, s, s, s, s, s, s, s, s, s);

    private sealed class Steps(MethodInstanceModel opened, MethodInstanceModel specialized, MethodInstanceModel uncalled,
        MethodInstanceModel unchanged) : ICallArgumentConstantCollector,
        INonNullReturnFinder, ICallReachResolver, IOpenMethodFinder, IUnseenSiteOpener, IParameterInputSolver,
        IConstantRelianceVerifier, IConstantRelianceRecorder, IConstantArgumentSpecializer, IRewrittenCallReader
    {
        private bool _specialized;
        private int _uncalled;

        public ConstantSpecialization Specialization { get; } = new(Echo(9).Body, []);
        public List<string> Recorded { get; } = [];
        public int Verified { get; private set; }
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

        public void Verify(Dictionary<string, HashSet<ScalarConstant>?[]> relied, ManagedMethodBody[] bodies, bool[] open,
            HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets) => Verified++;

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
