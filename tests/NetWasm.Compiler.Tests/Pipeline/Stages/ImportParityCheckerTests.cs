// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class ImportParityCheckerTests
{
    private readonly List<object?[]> _prepared = [];
    private readonly List<object?[]> _verified = [];
    private readonly ReachableProgram _reference = ValidationTestData.Program();

    [Theory]
    [InlineData(false, FinalWasmOptimization.O0)]
    [InlineData(true, FinalWasmOptimization.O1)]
    [InlineData(true, FinalWasmOptimization.Oz)]
    public void AnOptimizedOrUnverifiedCompileHasNoReference(bool verify, FinalWasmOptimization optimization)
    {
        Check(StageFixtures.Run(EmissionFixtures.Options with { VerifyImportParity = verify, Optimization = optimization }));

        Assert.Empty(_prepared);
        Assert.Empty(_verified);
    }

    // A hot-reload build keeps the code of types a patch may add, whose imports O1 drops.
    [Fact]
    public void AHotReloadBuildHasNoReference()
    {
        Check(StageFixtures.Run(EmissionFixtures.Options with
        {
            VerifyImportParity = true,
            Optimization = FinalWasmOptimization.O0,
            HotReloadAssemblies = ["app"],
        }));

        Assert.Empty(_prepared);
    }

    // The reference is the program O1 reaches without the folds across methods, under the compile's own switches; it writes
    // no diagnostics over the compile's own.
    [Theory]
    [InlineData(FinalWasmOptimization.None, false)]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O0, true)]
    public void AnUnoptimizedCompileIsVerifiedAgainstO1(FinalWasmOptimization optimization, bool switched)
    {
        var overrides = switched ? new WasmOptimizationOverrides(LoopUnrolling: ManagedLoopUnrolling.Enabled) : null;
        var run = StageFixtures.Run(EmissionFixtures.Options with
        {
            VerifyImportParity = true,
            Optimization = optimization,
            DiagnosticTracePath = "trace",
            DiagnosticLogPath = "log",
            OptimizationOverrides = overrides,
        });
        run.Stage = "analysis";

        Check(run);

        var options = Assert.IsType<CompilerOptions>(Assert.Single(_prepared)[1]);
        Assert.Equal((FinalWasmOptimization.O1, null, null),
            (options.Optimization, options.DiagnosticTracePath, options.DiagnosticLogPath));
        Assert.Equal((overrides ?? new WasmOptimizationOverrides()) with
        {
            ManagedMethodInlining = ManagedMethodInlining.Disabled,
            ConstantArgumentPropagation = ManagedConstantArgumentPropagation.Disabled,
            ConstantCallFolding = ManagedConstantCallFolding.Disabled,
            StaticArrayPopulationElimination = ManagedStaticArrayPopulationElimination.Disabled,
            KnownArgumentSpecialization = ManagedKnownArgumentSpecialization.Disabled,
            UntakenBranchElimination = ManagedUntakenBranchElimination.Disabled,
        }, options.OptimizationOverrides);
        var verified = Assert.Single(_verified);
        Assert.Same(StageFixtures.Program, verified[0]);
        Assert.Same(_reference, verified[1]);
        Assert.Equal("analysis", run.Stage);
    }

    [Fact]
    public void AFailureIsReportedAtItsOwnStage()
    {
        var run = StageFixtures.Run(EmissionFixtures.Options with { VerifyImportParity = true, Optimization = FinalWasmOptimization.O0 });

        Assert.Throws<InvalidOperationException>(() => Check(run, new InvalidOperationException("differs")));

        Assert.Equal("import parity", run.Stage);
    }

    private void Check(CompilationRun run, Exception? failure = null) => new ImportParityChecker(
        StageFixtures.Recording<ICompilationPreparationBuilder>(_prepared, StageFixtures.Prepared),
        EmissionFixtures.Fake<ICompilationAnalysisBuilder>((_, _) => new CompilationAnalysis(_reference)),
        EmissionFixtures.Fake<IImportParityVerifier>((_, arguments) =>
        {
            if (failure is not null) throw failure;
            _verified.Add(arguments);
            return null;
        }), new ManagedOptimizationModeResolver()).Check(run, StageFixtures.Metadata, StageFixtures.Program);
}
