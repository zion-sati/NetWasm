// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class ComponentCoreModuleOptimizerTests
{
    [Theory]
    [InlineData("wasm32", FinalWasmOptimization.None, null)]
    [InlineData("wasm64", FinalWasmOptimization.None, null)]
    [InlineData("wasm32", FinalWasmOptimization.O0, null)]
    [InlineData("wasm32", FinalWasmOptimization.O1, "-O1")]
    [InlineData("wasm32", FinalWasmOptimization.O2, "-O2")]
    [InlineData("wasm32", FinalWasmOptimization.O3, "-O3")]
    [InlineData("wasm32", FinalWasmOptimization.Os, "-Os")]
    [InlineData("wasm32", FinalWasmOptimization.Oz, "-Oz")]
    [InlineData("wasm64", FinalWasmOptimization.Oz, "-Oz")]
    [InlineData("wasm64", FinalWasmOptimization.O0, null)]
    [InlineData("wasm64", FinalWasmOptimization.O1, "-O1")]
    [InlineData("wasm64", FinalWasmOptimization.O2, "-O2")]
    [InlineData("wasm64", FinalWasmOptimization.O3, "-O3")]
    [InlineData("wasm64", FinalWasmOptimization.Os, "-Os")]
    public void FinalizesWithSelectedPolicyAndTargetFeatures(
        string width, FinalWasmOptimization optimization, string? flag)
    {
        var stages = new RecordingStages();
        var target = width == "wasm64" ? ComponentTarget.Wasm64Wasi03 : ComponentTarget.Wasm32Wasi03;

        Create(stages).Optimize("input", "output", target, optimization);

        Assert.Equal(target, stages.ValidationTarget);
        Assert.Equal("input", stages.InspectedPath);
        if (flag is null)
        {
            Assert.Equal(["exists", "validate", "cleanup"], stages.Calls);
            Assert.Equal("input", stages.ValidationPath);
            Assert.Equal(("input", "output"), stages.AnnotationCleanup);
            Assert.Empty(stages.Arguments);
            return;
        }
        Assert.Equal(["exists", "optimize", "cleanup", .. SplitAt(optimization), "validate"], stages.Calls);
        Assert.Equal("output", stages.ValidationPath);
        Assert.Equal(("output", "output"), stages.AnnotationCleanup);
        var expected = new List<string>
        {
            "input", flag, "--remove-unused-module-elements", "--strip-debug",
            "--enable-multimemory", "--enable-exception-handling", "--enable-reference-types", "--enable-multivalue",
            "--enable-bulk-memory", "--enable-nontrapping-float-to-int", "--enable-simd",
        };
        if (width == "wasm64") expected.Add("--enable-memory64");
        // O3 and Oz bound the size of a function Binaryen inlines into its one caller.
        if (optimization is FinalWasmOptimization.O3 or FinalWasmOptimization.Oz)
            expected.AddRange(["--one-caller-inline-max-function-size", ComponentCoreModuleOptimizer.OneCallerInlineMaxFunctionSize]);
        // After the preset, the locals it leaves unread are removed.
        expected.AddRange(["--simplify-locals-notee-nostructure", "--vacuum", "--reorder-locals"]);
        expected.AddRange(["--output", "output"]);
        Assert.Equal(expected, stages.Arguments);
    }

    [Fact]
    public void AProjectThatConvergesRepeatsThePresetUntilTheModuleStopsShrinking()
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3, converge: true);

        Assert.Equal(["input", "-O3", "--converge", "--remove-unused-module-elements"], stages.Arguments.Take(4));
    }

    // The merge reads what wasm-opt wrote, and every other edit of the final code runs on the merged module.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void SimilarFunctionsAreMergedFirstAfterThePasses(FinalWasmOptimization optimization)
    {
        var merged = new RecordingStages();
        var separate = new RecordingStages();

        Create(merged).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization, mergeSimilarFunctions: true,
            commutativeOperandOrder: CommutativeOperandOrderPolicy.ByLocal);
        Create(separate).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization);

        Assert.Equal(["exists", "optimize", "cleanup", "merge", "order", .. SplitAt(optimization), "validate"], merged.Calls);
        Assert.Equal(("output", "output"), merged.SimilarFunctions);
        // wasm-opt runs as it does without the merge.
        Assert.Equal(separate.Arguments, merged.Arguments);
        Assert.DoesNotContain("merge", separate.Calls);
    }

    // A debug build's line table says which method each instruction is from, which a shared body has no answer for.
    [Fact]
    public void AModuleThatKeepsItsNamesKeepsItsFunctions()
    {
        var stages = new RecordingStages();

        Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz, keepNames: true, mergeSimilarFunctions: true);

        Assert.DoesNotContain("merge", stages.Calls);
    }

    // wasm-opt reads relaxed SIMD only with its feature on, and the output is validated with it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProjectThatAsksForRelaxedSimdEnablesItInTheOptimizerAndTheValidation(bool relaxed)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz, relaxedSimd: relaxed);

        Assert.Equal(relaxed, stages.Arguments.Contains("--enable-relaxed-simd"));
        Assert.Equal(relaxed, stages.RelaxedSimd);
        Assert.Equal(["--output", "output"], stages.Arguments.TakeLast(2));
    }

    // The effects are found before the preset, whose passes use them.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModuleThatAsksForFunctionEffectsGetsThemBeforeThePreset(bool converge)
    {
        var (without, with) = (new RecordingStages(), new RecordingStages());

        Create(without).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz, converge);
        Create(with).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz, converge, functionEffects: true);

        Assert.Equal(["input", "--generate-global-effects", .. without.Arguments.Skip(1)], with.Arguments);
        Assert.DoesNotContain("--generate-global-effects", without.Arguments);
    }

    // None and O0 run no wasm-opt; the module is validated before the edits and again after them.
    [Theory]
    [InlineData(LoopBranchLayoutPolicy.Disabled, 1)]
    [InlineData(LoopBranchLayoutPolicy.FallThrough, 2)]
    public void WithoutPassesRelaxedSimdReachesEveryValidation(LoopBranchLayoutPolicy layout, int validations)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O0,
            loopBranchLayout: layout, relaxedSimd: true);

        Assert.Equal(validations, stages.Calls.Count(static call => call == "validate"));
        Assert.True(stages.EveryValidationRelaxed);
    }

    // O0 runs no Binaryen passes, so there is nothing to merge, as there is nothing to converge.
    [Fact]
    public void O0IgnoresTheMerge()
    {
        var stages = new RecordingStages();

        Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O0, mergeSimilarFunctions: true);

        Assert.Equal(["exists", "validate", "cleanup"], stages.Calls);
    }

    // A Debug build that is optimized keeps its name section: wasm-opt writes names with --debuginfo and drops them
    // with --strip-debug.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeepingNamesKeepsTheNameSection(bool keepNames)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz, keepNames: keepNames);

        Assert.Equal(keepNames, stages.Arguments.Contains("--debuginfo"));
        Assert.Equal(!keepNames, stages.Arguments.Contains("--strip-debug"));
    }

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void WithLowMemoryUnusedTheOptimizerMayFoldAddedConstantsIntoOffsets(string width)
    {
        var stages = new RecordingStages();
        var target = width == "wasm64" ? ComponentTarget.Wasm64Wasi03 : ComponentTarget.Wasm32Wasi03;

        Create(stages).Optimize("input", "output", target, FinalWasmOptimization.Oz, lowMemoryUnused: true);

        Assert.Single(stages.Arguments, "--low-memory-unused");
        Assert.Equal(["--output", "output"], stages.Arguments.TakeLast(2));
    }

    [Fact]
    public void WithoutLowMemoryUnusedTheOptimizerKeepsAddedConstants()
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3);

        Assert.DoesNotContain("--low-memory-unused", stages.Arguments);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void PresetsThatSkipTheOptimizerIgnoreLowMemoryUnused(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization, lowMemoryUnused: true);

        Assert.Empty(stages.Arguments);
        Assert.Equal(["exists", "validate", "cleanup"], stages.Calls);
    }

    [Theory]
    [InlineData("bad module\n", "bad module")]
    [InlineData("", "it exited with code 1 without an error message")]
    public void OptimizerFailureStopsValidationAndAnnotationCleanup(string error, string expected)
    {
        var stages = new RecordingStages { Result = new(1, "", error) };

        var exception = Assert.Throws<CompilerException>(() => Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz));

        Assert.Equal(DiagnosticCode.ComponentToolchain, exception.Diagnostic.Code);
        Assert.Contains(expected, exception.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(["exists", "optimize"], stages.Calls);
        Assert.Null(stages.ValidationPath);
        Assert.Null(stages.AnnotationCleanup);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ValidationFailureStopsAnnotationCleanupOrReturn(FinalWasmOptimization optimization)
    {
        var failure = new CompilerException(new CompilerDiagnostic(DiagnosticCode.ComponentContract, "invalid core"));
        var stages = new RecordingStages { ValidationFailure = failure };

        Assert.Same(failure, Assert.Throws<CompilerException>(() => Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm64Wasi03, optimization)));

        Assert.Equal(optimization == FinalWasmOptimization.None ? "input" : "output", stages.ValidationPath);
        Assert.Equal(ComponentTarget.Wasm64Wasi03, stages.ValidationTarget);
        var expected = new List<string> { "exists" };
        if (optimization != FinalWasmOptimization.None) expected.AddRange(["optimize", "cleanup", "split"]);
        expected.Add("validate");
        Assert.Equal(expected, stages.Calls);
        if (optimization == FinalWasmOptimization.None) Assert.Null(stages.AnnotationCleanup);
        else Assert.Equal(("output", "output"), stages.AnnotationCleanup);
    }

    [Fact]
    public void NonePropagatesAnnotationCleanupFailureAfterValidationWithoutOptimization()
    {
        var failure = new IOException("cleanup failure");
        var stages = new RecordingStages { AnnotationCleanupFailure = failure };

        Assert.Same(failure, Assert.Throws<IOException>(() => Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.None)));

        Assert.Equal(["exists", "validate", "cleanup"], stages.Calls);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OptimizedCleanupFailureStopsValidation(FinalWasmOptimization optimization)
    {
        var failure = new IOException("cleanup failure");
        var stages = new RecordingStages { AnnotationCleanupFailure = failure };
        Assert.Same(failure, Assert.Throws<IOException>(() => Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm32Wasi03, optimization)));
        Assert.Equal(["exists", "optimize", "cleanup"], stages.Calls);
        Assert.Null(stages.ValidationPath);
    }

    [Fact]
    public void MissingInputStopsAllLaterCapabilities()
    {
        var stages = new RecordingStages { Exists = false };

        var exception = Assert.Throws<CompilerException>(() => Create(stages).Optimize(
            "input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.Oz));

        Assert.Equal(DiagnosticCode.ComponentContract, exception.Diagnostic.Code);
        Assert.Equal(["exists"], stages.Calls);
    }

    [Fact]
    public void InvalidArgumentsStopAllCapabilities()
    {
        var stages = new RecordingStages();
        var optimizer = Create(stages);
        Assert.Throws<ArgumentException>(() => optimizer.Optimize(" ", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.None));
        Assert.Throws<ArgumentNullException>(() => optimizer.Optimize(null!, "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.None));
        Assert.Throws<ArgumentException>(() => optimizer.Optimize("input", " ", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.None));
        Assert.Throws<ArgumentNullException>(() => optimizer.Optimize("input", null!, ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.None));
        Assert.Throws<ArgumentNullException>(() => optimizer.Optimize("input", "output", null!, FinalWasmOptimization.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => optimizer.Optimize("input", "output", new("wasm128", "0.3", "utf8"), FinalWasmOptimization.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => optimizer.Optimize("input", "output", ComponentTarget.Wasm32Wasi03, (FinalWasmOptimization)42));
        Assert.Empty(stages.Calls);
    }

    // The layout runs on the module the last wasm-opt pass wrote, after the annotation cleanup and before the
    // validation, which checks what it wrote.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AFallThroughLayoutLaysOutTheOptimizedModuleBeforeValidation(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            loopBranchLayout: LoopBranchLayoutPolicy.FallThrough);

        Assert.Equal(["exists", "optimize", "cleanup", "layout", .. SplitAt(optimization), "validate"], stages.Calls);
        Assert.Equal(("output", "output"), stages.Layout);
        Assert.Equal("output", stages.ValidationPath);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void WithoutTheOptimizerAFallThroughLayoutLaysOutTheCleanedModuleAndValidatesIt(
        FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            loopBranchLayout: LoopBranchLayoutPolicy.FallThrough);

        Assert.Equal(["exists", "validate", "cleanup", "layout", "validate"], stages.Calls);
        Assert.Equal(("output", "output"), stages.Layout);
        Assert.Equal("output", stages.ValidationPath);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ADisabledLayoutLeavesTheModuleToWasmOpt(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization);

        Assert.DoesNotContain("layout", stages.Calls);
        Assert.Null(stages.Layout);
    }

    [Fact]
    public void LayoutFailureStopsValidation()
    {
        var failure = new IOException("layout failure");
        var stages = new RecordingStages { LayoutFailure = failure };

        Assert.Same(failure, Assert.Throws<IOException>(() => Create(stages).Optimize("input", "output",
            ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3, loopBranchLayout: LoopBranchLayoutPolicy.FallThrough)));

        Assert.Equal(["exists", "optimize", "cleanup", "layout"], stages.Calls);
        Assert.Null(stages.ValidationPath);
    }

    [Fact]
    public void AnUndefinedLayoutStopsAllCapabilities()
    {
        var stages = new RecordingStages();

        Assert.Throws<ArgumentOutOfRangeException>(() => Create(stages).Optimize("input", "output",
            ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3, loopBranchLayout: (LoopBranchLayoutPolicy)42));

        Assert.Empty(stages.Calls);
    }

    // The operand order runs on the module the last wasm-opt pass wrote, before the layout, which would otherwise lay
    // out code whose operands then move.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OperandsAreOrderedAfterWasmOptAndBeforeTheLayout(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            loopBranchLayout: LoopBranchLayoutPolicy.FallThrough,
            commutativeOperandOrder: CommutativeOperandOrderPolicy.ByLocal);

        Assert.Equal(["exists", "optimize", "cleanup", "order", "layout", .. SplitAt(optimization), "validate"], stages.Calls);
        Assert.Equal(("output", "output"), stages.OperandOrder);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void WithoutTheOptimizerAnOperandOrderOrdersTheCleanedModuleAndValidatesIt(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            commutativeOperandOrder: CommutativeOperandOrderPolicy.ByLocal);

        Assert.Equal(["exists", "validate", "cleanup", "order", "validate"], stages.Calls);
        Assert.Equal(("output", "output"), stages.OperandOrder);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ADisabledOperandOrderLeavesTheModuleToWasmOpt(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization);

        Assert.DoesNotContain("order", stages.Calls);
        Assert.Null(stages.OperandOrder);
    }

    [Fact]
    public void AnUndefinedOperandOrderStopsAllCapabilities()
    {
        var stages = new RecordingStages();

        Assert.Throws<ArgumentOutOfRangeException>(() => Create(stages).Optimize("input", "output",
            ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3,
            commutativeOperandOrder: (CommutativeOperandOrderPolicy)42));

        Assert.Empty(stages.Calls);
    }

    // A held value's local is written with the loop's own operands, so it is there before they are ordered.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ValuesAreHeldAfterWasmOptAndBeforeTheOrder(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            loopBranchLayout: LoopBranchLayoutPolicy.FallThrough,
            commutativeOperandOrder: CommutativeOperandOrderPolicy.ByLocal,
            loopValueHolding: LoopValueHoldingPolicy.InnermostLoops);

        Assert.Equal(["exists", "optimize", "cleanup", "hold", "order", "layout", .. SplitAt(optimization), "validate"], stages.Calls);
        Assert.Equal(("output", "output", false), stages.HeldValues);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void WithoutTheOptimizerValuesAreHeldInTheCleanedModuleWhichIsValidated(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            loopValueHolding: LoopValueHoldingPolicy.InnermostLoopsKeepingTraps);

        Assert.Equal(["exists", "validate", "cleanup", "hold", "validate"], stages.Calls);
        Assert.Equal(("output", "output", true), stages.HeldValues);
    }

    [Fact]
    public void WithoutItsPolicyNoValueIsHeldAndAnUndefinedOneStopsAllCapabilities()
    {
        var stages = new RecordingStages();

        Assert.Throws<ArgumentOutOfRangeException>(() => Create(stages).Optimize("input", "output",
            ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3, loopValueHolding: (LoopValueHoldingPolicy)42));
        Assert.Empty(stages.Calls);

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, FinalWasmOptimization.O3);
        Assert.DoesNotContain("hold", stages.Calls);
    }

    // The presets that shrink join checks into one branch, so the split runs after them, last, and after no other.
    [Theory]
    [InlineData(FinalWasmOptimization.None, false)]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, false)]
    [InlineData(FinalWasmOptimization.O2, false)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Os, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void AShrinkingPresetsJoinedTrapBranchesAreSplitLastBeforeValidation(FinalWasmOptimization optimization, bool splits)
    {
        var stages = new RecordingStages();

        Create(stages).Optimize("input", "output", ComponentTarget.Wasm32Wasi03, optimization,
            commutativeOperandOrder: CommutativeOperandOrderPolicy.ByLocal);

        Assert.Equal(splits, stages.Calls.Contains("split"));
        if (!splits) return;
        Assert.Equal(["exists", "optimize", "cleanup", "order", "split", "validate"], stages.Calls);
        Assert.Equal(("output", "output"), stages.TrapBranchSplit);
        Assert.Equal("output", stages.ValidationPath);
    }

    [Fact]
    public void ConstructorRejectsMissingCapabilities()
    {
        var stages = new RecordingStages();
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(null!, stages, stages, stages, stages, stages, stages, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, null!, stages, stages, stages, stages, stages, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, null!, stages, stages, stages, stages, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, stages, null!, stages, stages, stages, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, stages, stages, null!, stages, stages, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, stages, stages, stages, null!, stages, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, stages, stages, stages, stages, null!, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, stages, stages, stages, stages, stages, null!, stages));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleOptimizer(stages, stages, stages, stages, stages, stages, stages, stages, null!));
        Assert.Empty(stages.Calls);
    }

    private static IComponentCoreModuleOptimizer Create(RecordingStages stages) =>
        Assert.IsAssignableFrom<IComponentCoreModuleOptimizer>(
            new ComponentCoreModuleOptimizer(stages, stages, stages, stages, stages, stages, stages, stages, stages));

    // Only the presets that shrink join checks, so only after them is there anything to split.
    private static string[] SplitAt(FinalWasmOptimization optimization) =>
        optimization is FinalWasmOptimization.Os or FinalWasmOptimization.Oz ? ["split"] : [];

    private sealed class RecordingStages : IBinaryenToolRunner, IFileExistence,
        IWasmCoreModuleValidator, IWasmCoreModuleInlineAnnotationEditor, IWasmCoreModuleLoopBranchLayoutEditor,
        IWasmCoreModuleCommutativeOperandOrderEditor, IWasmCoreModuleHeldValueEditor, IWasmCoreModuleTrapBranchSplitEditor,
        IWasmCoreModuleSimilarFunctionEditor
    {
        public Exception? LayoutFailure { get; init; }
        public (string, string)? Layout { get; private set; }
        public (string, string)? OperandOrder { get; private set; }
        public (string, string, bool)? HeldValues { get; private set; }
        public (string, string)? TrapBranchSplit { get; private set; }
        public (string, string)? SimilarFunctions { get; private set; }

        public List<string> Calls { get; } = [];
        public bool Exists { get; init; } = true;
        public ToolResult Result { get; init; } = new(0, "", "");
        public Exception? ValidationFailure { get; init; }
        public Exception? AnnotationCleanupFailure { get; init; }
        public string? InspectedPath { get; private set; }
        public string? ValidationPath { get; private set; }
        public ComponentTarget? ValidationTarget { get; private set; }
        public bool RelaxedSimd { get; private set; }
        public bool EveryValidationRelaxed { get; private set; } = true;
        public (string, string)? AnnotationCleanup { get; private set; }
        public ImmutableArray<string> Arguments { get; private set; } = [];

        bool IFileExistence.Exists(string path)
        {
            Calls.Add("exists");
            InspectedPath = path;
            return Exists;
        }

        public ToolResult Run(string toolId, ImmutableArray<string> arguments)
        {
            Assert.Equal(BinaryenToolIds.WasmOpt, toolId);
            Calls.Add("optimize");
            Arguments = arguments;
            return Result;
        }

        public void Validate(string path, ComponentTarget target, bool relaxedSimd = false)
        {
            Calls.Add("validate");
            RelaxedSimd = relaxedSimd;
            EveryValidationRelaxed &= relaxedSimd;
            ValidationPath = path;
            ValidationTarget = target;
            if (ValidationFailure is not null) throw ValidationFailure;
        }

        void IWasmCoreModuleInlineAnnotationEditor.Rewrite(string inputPath, string outputPath, WasmInlineAnnotationSelection selection)
        {
            Assert.Equal(WasmInlineAnnotationSelection.Remove, selection);
            Calls.Add("cleanup");
            AnnotationCleanup = (inputPath, outputPath);
            if (AnnotationCleanupFailure is not null) throw AnnotationCleanupFailure;
        }

        WasmLoopBranchLayoutCounts IWasmCoreModuleLoopBranchLayoutEditor.LayOut(string inputPath, string outputPath)
        {
            Calls.Add("layout");
            Layout = (inputPath, outputPath);
            if (LayoutFailure is not null) throw LayoutFailure;
            return new(Exits: 1);
        }

        int IWasmCoreModuleCommutativeOperandOrderEditor.Order(string inputPath, string outputPath)
        {
            Calls.Add("order");
            OperandOrder = (inputPath, outputPath);
            return 1;
        }

        int IWasmCoreModuleHeldValueEditor.Hold(string inputPath, string outputPath, bool keepsTraps)
        {
            Calls.Add("hold");
            HeldValues = (inputPath, outputPath, keepsTraps);
            return 1;
        }

        int IWasmCoreModuleSimilarFunctionEditor.Merge(string inputPath, string outputPath)
        {
            Calls.Add("merge");
            SimilarFunctions = (inputPath, outputPath);
            return 1;
        }

        int IWasmCoreModuleTrapBranchSplitEditor.Split(string inputPath, string outputPath)
        {
            Calls.Add("split");
            TrapBranchSplit = (inputPath, outputPath);
            return 1;
        }
    }
}
