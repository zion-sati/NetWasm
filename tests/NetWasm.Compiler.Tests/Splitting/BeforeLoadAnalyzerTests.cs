// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class BeforeLoadAnalyzerTests
{
    private static readonly MetadataCompilationSnapshot Metadata = SplittingFixtures.Metadata();
    private static readonly MethodInstanceModel Unknown = SplittingFixtures.Instance(SplittingFixtures.Method(9, "Unknown"));

    private readonly Analysis _analysis = new();

    // The analysis starts from every body the compile emits, the lambda's alone replaced, and what it reaches is the answer.
    [Fact]
    public void FollowsTheSettledBodiesWithTheLambdasReplaced()
    {
        var main = Body(1, "Main");
        var lambda = Body(2, "Lambda");
        _analysis.Reached = ValidationTestData.Program() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(SplittingFixtures.Key(1), main).ToProgramDictionary(),
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("G", main).ToProgramDictionary(),
        };

        var before = Analyzer().Analyze(Metadata, SplittingFixtures.Preparation, Settled(main, lambda),
            new HashSet<EntityKey> { SplittingFixtures.Key(2), SplittingFixtures.Key(3) }, Unknown);

        Assert.Equal([SplittingFixtures.Key(1)], before.Methods);
        Assert.Equal(["G"], before.Constructed);
        var started = Assert.IsAssignableFrom<ImmutableDictionary<string, CilMethodBody>>(_analysis.Started);
        Assert.Equal(2, started.Count);
        Assert.Same(main.Body, started[main.Method.CanonicalName]);
        Assert.Same(Analysis.Stubbed, started[lambda.Method.CanonicalName]);
        Assert.Equal((lambda.Body, lambda.Method, Unknown), Assert.Single(_analysis.Stubs));
    }

    [Fact]
    public void NeedsItsActorsAndInputs()
    {
        var analyzer = Analyzer();
        var lambdas = new HashSet<EntityKey>();

        Assert.Throws<ArgumentNullException>("settledPrograms", () => new BeforeLoadAnalyzer(null!, _analysis));
        Assert.Throws<ArgumentNullException>("stubs", () => new BeforeLoadAnalyzer(_analysis, null!));
        Assert.Throws<ArgumentNullException>("program", () =>
            analyzer.Analyze(Metadata, SplittingFixtures.Preparation, null!, lambdas, Unknown));
        Assert.Throws<ArgumentNullException>("lambdas", () =>
            analyzer.Analyze(Metadata, SplittingFixtures.Preparation, Settled(), null!, Unknown));
    }

    private BeforeLoadAnalyzer Analyzer() => new(_analysis, _analysis);

    private static SettledProgram Settled(params ManagedMethodBody[] bodies) => new(
        bodies.ToImmutableDictionary(body => body.Method.CanonicalName, body => body.Body),
        bodies.ToLookup(body => body.Method.Definition.Key, body => body.Method));

    private static ManagedMethodBody Body(int row, string name)
    {
        var method = SplittingFixtures.Method(row, name);
        return ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
            method, SplittingFixtures.Instance(method));
    }

    private sealed class Analysis : IProgramReachabilityBuilder, ILazyPieceBodyStubber
    {
        public static CilMethodBody Stubbed { get; } = Body(8, "Stubbed").Body;

        public ReachableProgram Reached { get; set; } = ValidationTestData.Program();

        public ImmutableDictionary<string, CilMethodBody>? Started { get; private set; }

        public List<(CilMethodBody, MethodInstanceModel, MethodInstanceModel)> Stubs { get; } = [];

        public ProgramReachability Reach(MetadataCompilationSnapshot metadata, CompilationPreparation preparation,
            ImmutableDictionary<string, CilMethodBody>? startingBodies)
        {
            Assert.Same(Metadata, metadata);
            Assert.Same(SplittingFixtures.Preparation, preparation);
            Started = startingBodies;
            return new(Reached, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        }

        public CilMethodBody Stub(CilMethodBody body, MethodInstanceModel lambda, MethodInstanceModel unknown)
        {
            Stubs.Add((body, lambda, unknown));
            return Stubbed;
        }
    }
}
