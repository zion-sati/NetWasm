// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesProgramCheckerTests
{
    private static readonly ReachableProgram Program = ValidationTestData.Program();

    private readonly StageCapabilities _capabilities = new();

    [Fact]
    public void AnOrdinaryCompileIsNotChecked()
    {
        Checker([Site]).Check(StageFixtures.Run(), StageFixtures.Metadata);

        Assert.Empty(_capabilities.Calls);
    }

    // Whether a program compiles does not depend on its level, so the check reads what the development mode reaches. It
    // writes no diagnostics over the compile's own.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheDevelopmentModesProgramIsCheckedAtEveryLevel(FinalWasmOptimization optimization)
    {
        var options = EmissionFixtures.Options with
        {
            Barebones = true,
            Optimization = optimization,
            OptimizationOverrides = new(LoopUnrolling: ManagedLoopUnrolling.Enabled),
            DiagnosticTracePath = "trace",
            DiagnosticLogPath = "log",
        };

        Checker([]).Check(StageFixtures.Run(options), StageFixtures.Metadata);

        Assert.Equal([EmissionFixtures.Snapshot, options], _capabilities.ArgumentsOf<IBarebonesEntryPointValidator>());
        Assert.Equal(typeof(IBarebonesEntryPointValidator), _capabilities.Calls[0].Capability);
        Assert.Equal([EmissionFixtures.Snapshot, options with
        {
            Optimization = FinalWasmOptimization.O0,
            OptimizationOverrides = null,
            DiagnosticTracePath = null,
            DiagnosticLogPath = null,
        }], _capabilities.ArgumentsOf<ICompilationPreparationBuilder>());
        Assert.Equal([EmissionFixtures.Snapshot, StageFixtures.Prepared, null], _capabilities.ArgumentsOf<IProgramReachabilityBuilder>());
        var searched = _capabilities.ArgumentsOf<IBarebonesSiteFinder>();
        Assert.Equal(Program, Assert.IsType<ProgramReachability>(searched[0]).Program);
        Assert.Equal(_capabilities.ArgumentsOf<ICompilationPreparationBuilder>()[1], searched[1]);
        Assert.DoesNotContain(_capabilities.Calls, static call => call.Capability == typeof(IBarebonesSiteFormatter));
    }

    [Fact]
    public void OneErrorNamesEverySite()
    {
        var failure = Assert.Throws<CompilerException>(() => Checker([Site]).Check(
            StageFixtures.Run(EmissionFixtures.Options with { Barebones = true }), StageFixtures.Metadata));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.EndsWith("at: A (IL_0001): throw; B (IL_0002): catch", failure.Diagnostic.Message, StringComparison.Ordinal);
        var arguments = _capabilities.ArgumentsOf<IBarebonesSiteFormatter>();
        Assert.Equal([Site], Assert.IsType<ImmutableArray<BarebonesSite>>(arguments[0]));
        Assert.Same(EmissionFixtures.Snapshot, arguments[1]);
        Assert.Same(StageFixtures.Metadata.Symbols, arguments[2]);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var (entries, preparation, reachability, sites, formatter) = (_capabilities.Of<IBarebonesEntryPointValidator>(),
            _capabilities.Of<ICompilationPreparationBuilder>(),
            _capabilities.Of<IProgramReachabilityBuilder>(), _capabilities.Of<IBarebonesSiteFinder>(), _capabilities.Of<IBarebonesSiteFormatter>());
        Assert.Throws<ArgumentNullException>(() => new BarebonesProgramChecker(null!, preparation, reachability, sites, formatter));
        Assert.Throws<ArgumentNullException>(() => new BarebonesProgramChecker(entries, null!, reachability, sites, formatter));
        Assert.Throws<ArgumentNullException>(() => new BarebonesProgramChecker(entries, preparation, null!, sites, formatter));
        Assert.Throws<ArgumentNullException>(() => new BarebonesProgramChecker(entries, preparation, reachability, null!, formatter));
        Assert.Throws<ArgumentNullException>(() => new BarebonesProgramChecker(entries, preparation, reachability, sites, null!));
        Assert.Throws<ArgumentNullException>(() => Checker([]).Check(null!, StageFixtures.Metadata));
        Assert.Throws<ArgumentNullException>(() => Checker([]).Check(StageFixtures.Run(), null!));
    }

    private static BarebonesSite Site { get; } = new(ValidationTestData.Instance(), new(1, "throw"));

    private BarebonesProgramChecker Checker(ImmutableArray<BarebonesSite> sites) => new(
        _capabilities.Of<IBarebonesEntryPointValidator>(),
        _capabilities.Of<ICompilationPreparationBuilder>(StageFixtures.Prepared),
        _capabilities.Of<IProgramReachabilityBuilder>(new ProgramReachability(Program, ValidationTestData.Types(),
            ValidationTestData.Fields(), ValidationTestData.Methods(), ValidationTestData.TypeClassifier(),
            EmissionFixtures.Fake<ITypeDefinitionResolver>((_, _) => null), EmissionFixtures.Fake<ITypeIdentityResolver>((_, _) => null),
            ValidationTestData.MethodInstances(), ValidationTestData.Symbols(), EmissionFixtures.Fake<IRuntimeIntrinsicRegistry>((_, _) => null))),
        _capabilities.Of<IBarebonesSiteFinder>(sites),
        _capabilities.Of<IBarebonesSiteFormatter>(ImmutableArray.Create("A (IL_0001): throw", "B (IL_0002): catch")));
}
