// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// The analyzer asks for the starting body, its optimization, the comparisons with typeof, what each group can throw, the
// instructions' facts, the types the optimization stopped constructing and the comparisons' facts, in that order, and puts
// their answers together.
public sealed class ReachableMethodAnalyzerTests
{
    private static readonly EntityKey CatchType = new(Assembly, 90);

    private readonly Starting _starting = new();
    private readonly BodyOptimizer _optimizer = new();
    private readonly Partitioner _typeSwitches = new();
    private readonly Exceptions _exceptions = new();
    private readonly Instructions _instructions = new();
    private readonly Removed _removed = new();
    private readonly SwitchFacts _facts = new();
    private readonly Contributions _contributions = new();
    private readonly Items _items = new();

    [Fact]
    public void PutsTheAnswersOfItsActorsTogether()
    {
        var request = new ReachableMethodRequest(Method);

        var analysis = Create().Analyze(request);

        Assert.Same(request, _starting.Request);
        Assert.Same(request, _optimizer.Request);
        Assert.Same(_starting.Result, _optimizer.Starting);
        Assert.Same(_optimizer.Result.Final.ControlFlow.Graph, _typeSwitches.Graph);
        Assert.Same(_optimizer.Result.Final, _exceptions.Body);
        Assert.Same(Method, _instructions.Request!.Method);
        Assert.Same(_optimizer.Result.Final.Body, _instructions.Request.Body);
        Assert.Same(Method, _removed.Method);
        Assert.Same(_optimizer.Result, _removed.Bodies);
        Assert.Same(_instructions.Result, _removed.Facts);
        Assert.Same(_optimizer.Result.Final.Body, _facts.Body);
        Assert.Same(_instructions.Result, _facts.Instructions);
        Assert.Same(_exceptions.Result, _facts.Grouped);
        Assert.Same(_removed.Result, _facts.Removed);
        Assert.Same(Method, analysis.Method);
        Assert.Same(_optimizer.Result.Final, analysis.Body);
        Assert.Same(_instructions.Result, analysis.Instructions);
        Assert.Equal(_exceptions.Result.Requirements[0], analysis.Exceptions);
        Assert.Equal(_exceptions.Result.Regions[0], analysis.ReachableRegions);
        Assert.Equal(_facts.Result.RequiredTypes, analysis.RequiredTypes);
        Assert.Equal(_facts.Result.Groups, analysis.TypeSwitchGroups);
        Assert.Equal(_facts.Result.Offsets, analysis.TypeSwitchOffsets);
        Assert.Equal(_starting.Result.OptimizedAgain, analysis.OptimizedAgain);
        Assert.Same(Method, _contributions.Analysis!.Method);
        Assert.Equal(_facts.Result.Groups, _contributions.Analysis.TypeSwitchGroups);
        Assert.Equal(_contributions.Result, analysis.Contribution);
        Assert.Equal(_facts.Result.Groups, _items.Analysis!.TypeSwitchGroups);
        Assert.Equal([new(3, 4)], analysis.Items);
    }

    [Fact]
    public void OnlyTheCatchTypesOfTheHandlersOutsideEveryGroupAreTested()
    {
        _exceptions.Result = new(
            [[], []],
            [
                [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, CatchType, null), new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)],
                [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, new EntityKey(Assembly, 91), null)],
            ]);

        Assert.Equal([CatchType], Create().Analyze(new(Method)).CatchTypes);
    }

    [Fact]
    public void WithoutAPartitionTheBodyIsOnePart()
    {
        Create().Analyze(new(Method));

        Assert.True(_instructions.Request!.Groups.IsEmpty);
        Assert.Equal(0, _instructions.Request.GroupCount);
        Assert.Null(_exceptions.Partition);
        Assert.Equal(0, _exceptions.GroupCount);
        Assert.Null(_facts.Partition);
    }

    [Fact]
    public void ThePartitionsGroupsAreTheInstructionsPartsAndTheirCount()
    {
        _typeSwitches.Result = new([new(Site(Type("T")), -1), new(Site(Type("U")), -1)], [0, 1, 2]);

        Create().Analyze(new(Method));

        Assert.Equal(_typeSwitches.Result.Instructions, _instructions.Request!.Groups);
        Assert.Equal(2, _instructions.Request.GroupCount);
        Assert.Same(_typeSwitches.Result, _exceptions.Partition);
        Assert.Equal(2, _exceptions.GroupCount);
        Assert.Same(_typeSwitches.Result, _facts.Partition);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(null!, _optimizer, _typeSwitches, _exceptions, _instructions, _removed, _facts, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, null!, _typeSwitches, _exceptions, _instructions, _removed, _facts, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, null!, _exceptions, _instructions, _removed, _facts, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, _typeSwitches, null!, _instructions, _removed, _facts, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, _typeSwitches, _exceptions, null!, _removed, _facts, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, _typeSwitches, _exceptions, _instructions, null!, _facts, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, _typeSwitches, _exceptions, _instructions, _removed, null!, _contributions, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, _typeSwitches, _exceptions, _instructions, _removed, _facts, null!, _items));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzer(_starting, _optimizer, _typeSwitches, _exceptions, _instructions, _removed, _facts, _contributions, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Analyze(null!));
    }

    private ReachableMethodAnalyzer Create() => new(_starting, _optimizer, _typeSwitches, _exceptions, _instructions, _removed, _facts, _contributions, _items);

    private sealed class Items : IMethodItemFingerprinter
    {
        internal ReachableMethodAnalysis? Analysis { get; private set; }

        public ImmutableArray<InputFingerprint> Fingerprint(ReachableMethodAnalysis analysis)
        {
            Analysis = analysis;
            return [new(3, 4)];
        }
    }

    private sealed class Contributions : IMethodContributionFingerprinter
    {
        internal ReachableMethodAnalysis? Analysis { get; private set; }

        internal InputFingerprint Result { get; } = new(3, 5);

        public InputFingerprint Fingerprint(ReachableMethodAnalysis analysis)
        {
            Analysis = analysis;
            return Result;
        }
    }

    private sealed class Starting : IStartingBodyReader
    {
        public StartingBody Result { get; } = new(Straight(2), true);

        public ReachableMethodRequest? Request { get; private set; }

        public StartingBody Read(ReachableMethodRequest request)
        {
            Request = request;
            return Result;
        }
    }

    private sealed class BodyOptimizer : IReachableBodyOptimizer
    {
        public OptimizedBody Result { get; } = new(Managed(Straight(2)), Managed(Straight(3)), false);

        public ReachableMethodRequest? Request { get; private set; }

        public StartingBody? Starting { get; private set; }

        public OptimizedBody Optimize(ReachableMethodRequest request, StartingBody starting)
        {
            (Request, Starting) = (request, starting);
            return Result;
        }
    }

    private sealed class Partitioner : ITypeSwitchPartitioner
    {
        public TypeSwitchPartition? Result { get; set; }

        public ControlFlowGraph? Graph { get; private set; }

        public TypeSwitchPartition? Partition(ControlFlowGraph graph)
        {
            Graph = graph;
            return Result;
        }
    }

    private sealed class Exceptions : IGroupedExceptionFinder
    {
        public GroupedExceptions Result { get; set; } = new(
            [[new(ManagedExceptionKind.NullReference, null)]],
            [[new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, CatchType, null)]]);

        public ManagedMethodBody? Body { get; private set; }

        public TypeSwitchPartition? Partition { get; private set; }

        public int GroupCount { get; private set; }

        public GroupedExceptions Find(ManagedMethodBody body, TypeSwitchPartition? partition, int groupCount)
        {
            (Body, Partition, GroupCount) = (body, partition, groupCount);
            return Result;
        }
    }

    private sealed class Instructions : IReachabilityInstructionAnalyzer
    {
        public ReachabilityInstructionAnalysis Result { get; } = Facts([Type("X")]);

        public ReachabilityInstructionRequest? Request { get; private set; }

        public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
        {
            Request = request;
            return Result;
        }
    }

    private sealed class Removed : IRemovedConstructionFinder
    {
        public RemovedConstructions Result { get; } = new([Type("R")], ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>>.Empty);

        public MethodInstanceModel? Method { get; private set; }

        public OptimizedBody? Bodies { get; private set; }

        public ReachabilityInstructionAnalysis? Facts { get; private set; }

        public RemovedConstructions Find(MethodInstanceModel method, OptimizedBody bodies, ReachabilityInstructionAnalysis optimizedFacts)
        {
            (Method, Bodies, Facts) = (method, bodies, optimizedFacts);
            return Result;
        }
    }

    private sealed class SwitchFacts : ITypeSwitchFactsBuilder
    {
        public TypeSwitchFacts Result { get; } = new([Type("Q")], [], ImmutableDictionary<int, int>.Empty.Add(1, 0));

        public CilMethodBody? Body { get; private set; }

        public TypeSwitchPartition? Partition { get; private set; }

        public ReachabilityInstructionAnalysis? Instructions { get; private set; }

        public GroupedExceptions? Grouped { get; private set; }

        public RemovedConstructions? Removed { get; private set; }

        public TypeSwitchFacts Build(
            CilMethodBody body, TypeSwitchPartition? partition, ReachabilityInstructionAnalysis instructions,
            GroupedExceptions grouped, RemovedConstructions removed)
        {
            (Body, Partition, Instructions, Grouped, Removed) = (body, partition, instructions, grouped, removed);
            return Result;
        }
    }
}
