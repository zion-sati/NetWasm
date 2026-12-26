// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.EditedMethods;

// A body's length tells it from the others: each round of the reductions takes its first instruction.
public sealed class SettledMethodAnalyzerTests
{
    private static readonly MethodInstanceModel Edited = Method(1, "Edited");
    private static readonly EditedProgram Program = new([OwnerType], new Dictionary<EntityKey, string>());

    [Fact]
    public void AMethodIsReducedUntilNothingChanges()
    {
        var actors = new Actors(length: 4, settledLength: 2);

        var settled = Analyzer(actors).Analyze(Edited, Program);

        Assert.Equal((4, 2), (Length(settled.Written), Length(settled.Analysis.Body)));
        Assert.Equal([4, 3, 2], actors.Reduced);
        Assert.True(settled.IsReduced);
        Assert.False(Analyzer(new(length: 2, settledLength: 2)).Analyze(Edited, Program).IsReduced);
        Assert.False(settled.IsUndecided);
        Assert.All(actors.Allocated, types => Assert.Same(Program.AllocatedTypes, types));
    }

    // The detector reads the body before the reductions, which take what it looks for.
    [Theory]
    [InlineData(4, true)]
    [InlineData(2, false)]
    public void OnlyTheWrittenBodyIsAskedAbout(int undecidedLength, bool undecided)
    {
        var actors = new Actors(length: 4, settledLength: 2) { UndecidedLength = undecidedLength };

        Assert.Equal(undecided, Analyzer(actors).Analyze(Edited, Program).IsUndecided);
        Assert.Same(Program, actors.Asked);
    }

    // What it adds is the settled body's, and what it gives the receiver flow the same before and after.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMethodWhoseReductionsChangeTheFlowIsUndecided(bool changesFlow)
    {
        var actors = new Actors(length: 3, settledLength: 2) { ChangesFlow = changesFlow };

        var settled = Analyzer(actors).Analyze(Edited, Program);

        Assert.Equal(changesFlow, settled.IsUndecided);
        Assert.Equal(new InputFingerprint(2, changesFlow ? 2u : 0u), settled.Contribution);
        Assert.Equal((true, false), actors.Sites);
    }

    [Fact]
    public void TheMethodsProgramHoldsItsSitesAndTheTypes()
    {
        var body = Managed(Edited);
        var site = Site(body, Method(2, "Declared"));
        var test = new TypeTestSiteModel(body.Method.CanonicalName, 0, OwnerType, []);

        var program = new MethodProgramBuilder().Build(body, EditedMethodFixtures.NoSites with
        {
            DispatchCallSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(site.Key, site),
            TypeTestSites = ImmutableDictionary<string, TypeTestSiteModel>.Empty.Add(test.Key, test),
        }, [OwnerType, TaskType]);

        Assert.Same(body, Assert.Single(program.Methods).Value);
        Assert.Equal([OwnerType, TaskType], program.AllocatedTypes);
        Assert.Same(site, Assert.Single(program.DispatchCallSites).Value);
        Assert.Same(test, Assert.Single(program.TypeTestSites).Value);
    }

    [Fact]
    public void TheyNeedTheirInputs()
    {
        var actors = new Actors(1, 1);
        var builder = new MethodProgramBuilder();

        Assert.Throws<ArgumentNullException>("method", () => Analyzer(actors).Analyze(null!, Program));
        Assert.Throws<ArgumentNullException>("program", () => Analyzer(actors).Analyze(Edited, null!));
        Assert.Throws<ArgumentNullException>("analyzer", () => new SettledMethodAnalyzer(null!, actors, builder, actors, actors, actors));
        Assert.Throws<ArgumentNullException>("sites", () => new SettledMethodAnalyzer(actors, null!, builder, actors, actors, actors));
        Assert.Throws<ArgumentNullException>("programs", () => new SettledMethodAnalyzer(actors, actors, null!, actors, actors, actors));
        Assert.Throws<ArgumentNullException>("reductions", () => new SettledMethodAnalyzer(actors, actors, builder, null!, actors, actors));
        Assert.Throws<ArgumentNullException>("undecided", () => new SettledMethodAnalyzer(actors, actors, builder, actors, null!, actors));
        Assert.Throws<ArgumentNullException>("contributions", () => new SettledMethodAnalyzer(actors, actors, builder, actors, actors, null!));
        Assert.Throws<ArgumentNullException>("method", () => builder.Build(null!, EditedMethodFixtures.NoSites, []));
        Assert.Throws<ArgumentNullException>("sites", () => builder.Build(Managed(Edited), null!, []));
        Assert.Throws<ArgumentNullException>("allocatedTypes", () => builder.Build(Managed(Edited), EditedMethodFixtures.NoSites, null!));
    }

    private static int Length(ManagedMethodBody body) => body.Body.Instructions.Length;

    private static SettledMethodAnalyzer Analyzer(Actors actors) => new(actors, actors, new MethodProgramBuilder(), actors, actors, actors);

    private sealed class Actors(int length, int settledLength) : IReachableMethodAnalyzer, IAnalyzedSitePlanner, IReachableProgramReducer,
        IUndecidedBodyDetector, IMethodContributionReader
    {
        public int UndecidedLength { get; init; }

        public bool ChangesFlow { get; init; }

        public List<int> Reduced { get; } = [];

        public List<IReadOnlyCollection<CliTypeIdentity>> Allocated { get; } = [];

        public EditedProgram? Asked { get; private set; }

        public (bool Planned, bool Other) Sites { get; private set; }

        public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
        {
            CilInstruction[] code = request.RewrittenBody is { } rewritten ? [.. rewritten.Instructions]
                : [.. Enumerable.Repeat(Nop(), length - 1), Return()];
            return EditedMethodFixtures.Analysis(request.Method) with
            {
                Body = Managed(request.Method, code),
                Contribution = new((ulong)code.Length, 0),
            };
        }

        public AnalyzedSites Plan(IReadOnlyCollection<ReachableMethodAnalysis> analyses, IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
        {
            Allocated.Add(allocatedTypes);
            return EditedMethodFixtures.NoSites with { DispatchCallSites = EditedMethodFixtures.NoSites.DispatchCallSites.Add("site", null!) };
        }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            var (_, body) = Assert.Single(program.Methods);
            Reduced.Add(Length(body));
            return Length(body) == settledLength ? ImmutableDictionary<string, CilMethodBody>.Empty
                : ImmutableDictionary<string, CilMethodBody>.Empty.Add(body.Method.CanonicalName,
                    body.Body with { Instructions = body.Body.Instructions.RemoveAt(0) });
        }

        public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program)
        {
            Asked = program;
            Assert.Same(method, Assert.Single(alone.Methods).Value);
            return Length(method) == UndecidedLength;
        }

        public InputFingerprint Read(ReachableMethodAnalysis analysis, Func<string, bool> isDispatchSite)
        {
            Sites = (isDispatchSite("site"), isDispatchSite("other"));
            return analysis.Contribution with { Second = ChangesFlow ? (ulong)Length(analysis.Body) : 0 };
        }
    }
}
