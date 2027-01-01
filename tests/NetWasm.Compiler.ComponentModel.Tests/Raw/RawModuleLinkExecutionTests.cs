// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Snapshots;

namespace NetWasm.Compiler.ComponentModel.Tests.Raw;

public sealed class RawModuleLinkExecutionTests
{
    private static readonly string[] ExpectedStages = ["environment", "merge", "snapshot", "optimize", "publish"];

    private static ComponentCoreModuleMergeIntermediates Intermediates => new(
        Path.Combine("temporary", "sanitized.wasm"),
        Path.Combine("temporary", "runtime-sanitized.wasm"),
        Path.Combine("temporary", "merged.wasm"));

    [Fact]
    public void ResolvesOnceAndForwardsEffectiveSettingsWithoutReinterpretingPreset()
    {
        var stages = new RecordingStages();
        var resolver = new RecordingSettingsResolver();
        var options = new WasmOptimizationOverrides(ManagedInliningHints.Preserve);
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
        { OptimizationOverrides = options };
        var execution = Assert.IsAssignableFrom<IRawModuleLinkExecution>(new RawModuleLinkExecution(
            stages, stages, stages, stages, stages, resolver, stages, stages));
        execution.Run(request, CreateWorkspace(stages));
        Assert.Equal(1, resolver.Calls);
        Assert.Equal((FinalWasmOptimization.Oz, options), resolver.Request);
        Assert.Equal(WasmInlineAnnotationSelection.Preserve, stages.Merge!.ApplicationInlineAnnotations);
        Assert.Equal(WasmInlineAnnotationSelection.SizeAware, stages.Merge.RuntimeInlineAnnotations);
        Assert.Equal(FinalWasmOptimization.O1, stages.Optimization!.Value.Item4);
        Assert.True(stages.Converge);
        Assert.True(stages.MergeSimilarFunctions);
        Assert.True(stages.RelaxedSimd);
        Assert.True(stages.Merge.RelaxedSimd);
        Assert.True(stages.Snapshot!.Value.Item4);
        Assert.True(stages.LowMemoryUnused);
        Assert.Equal(LoopBranchLayoutPolicy.FallThrough, stages.LoopBranchLayout);
        Assert.Equal(CommutativeOperandOrderPolicy.ByLocal, stages.CommutativeOperandOrder);
        Assert.Equal(LoopValueHoldingPolicy.InnermostLoops, stages.LoopValueHolding);
    }

    [Fact]
    public void InvalidOverrideDisposesWorkspaceWithoutStartingLinkWork()
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03,
            FinalWasmOptimization.None)
        { OptimizationOverrides = new(ManagedInliningHints.Preserve) };
        Assert.Throws<ArgumentException>(() => CreateExecution(stages).Run(request, CreateWorkspace(stages)));
        Assert.Equal(["delete"], stages.Calls);
    }

    private sealed class RecordingSettingsResolver : IWasmOptimizationSettingsResolver
    {
        public int Calls { get; private set; }
        public (FinalWasmOptimization, WasmOptimizationOverrides?) Request { get; private set; }

        public WasmOptimizationSettings Resolve(FinalWasmOptimization preset, WasmOptimizationOverrides? options = null)
        {
            Calls++;
            Request = (preset, options);
            return new(
                FinalWasmOptimization.O1,
                ManagedOptimizationMode.Speed,
                WasmInlineAnnotationSelection.Preserve,
                WasmInlineAnnotationSelection.SizeAware,
                Converge: true,
                MergeSimilarFunctions: true,
                RelaxedSimd: true,
                LowMemoryUnused: true,
                LoopBranchLayout: LoopBranchLayoutPolicy.FallThrough,
                CommutativeOperandOrder: CommutativeOperandOrderPolicy.ByLocal,
                LoopValueHolding: LoopValueHoldingPolicy.InnermostLoops);
        }
    }

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void PreservesRawExportsAndPublishesOnlyAfterOptimization(string width)
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", new(width, "0.3", "utf8"));

        CreateExecution(stages).Run(request, CreateWorkspace(stages));

        Assert.Equal(["environment", "merge", "snapshot", "optimize", "publish", "delete"], stages.Calls);
        Assert.Equal((Path.Combine("temporary", "environment.wasm"), request.Target), stages.Environment);
        // The inputs merge as they are, with Oz's hint selections; no export is removed.
        Assert.Equal(new ComponentCoreModuleMergeRequest("application", "runtime",
            Path.Combine("temporary", "environment.wasm"), Path.Combine("temporary", "merged.wasm"), request.Target)
        {
            ApplicationInlineAnnotations = WasmInlineAnnotationSelection.Preserve,
            RuntimeInlineAnnotations = WasmInlineAnnotationSelection.SizeAware,
            Intermediates = Intermediates,
            KeepComponentTypes = false,
        }, stages.Merge);
        Assert.Equal((Path.Combine("temporary", "merged.wasm"), request.Target, false, false), stages.Snapshot);
        Assert.Equal((Path.Combine("temporary", "merged.wasm"), "linked", request.Target,
            FinalWasmOptimization.Oz), stages.Optimization);
        Assert.Equal(("linked", "output"), stages.Publication);
        Assert.Equal("temporary", stages.DeletedDirectory);
    }

    [Fact]
    public void AModuleWithItsOwnHostGetsItsIdBeforePublication()
    {
        var stages = new RecordingStages();
        var host = new ModuleHostInterface("interop.json", "1.0");
        CreateExecution(stages).Run(
            new("application", "runtime", "output", ComponentTarget.Wasm32Wasi03) { HostInterface = host }, CreateWorkspace(stages));
        Assert.Equal(["environment", "merge", "snapshot", "optimize", "interface", "publish", "delete"], stages.Calls);
        Assert.Equal(("linked", host), stages.Interface);
    }

    [Theory]
    [InlineData("environment", 1)]
    [InlineData("merge", 2)]
    [InlineData("snapshot", 3)]
    [InlineData("optimize", 4)]
    [InlineData("publish", 5)]
    public void FailureStopsLaterWorkAndDisposesOwnedWorkspace(string stage, int count)
    {
        var stages = new RecordingStages { FailingStage = stage };

        Assert.Same(stages.Failure, Assert.Throws<InvalidOperationException>(() => CreateExecution(stages).Run(
            new("application", "runtime", "output", ComponentTarget.Wasm64Wasi03), CreateWorkspace(stages))));

        Assert.Equal(ExpectedStages.Take(count).Append("delete"), stages.Calls);
        Assert.Equal("temporary", stages.DeletedDirectory);
        Assert.Null(stages.Publication);
    }

    [Fact]
    public void RejectsMissingInputsBeforeAcquiringWorkspaceOwnership()
    {
        var stages = new RecordingStages();
        var execution = CreateExecution(stages);
        Assert.Throws<ArgumentNullException>(() => execution.Run(null!, CreateWorkspace(stages)));
        Assert.Throws<ArgumentNullException>(() => execution.Run(
            new("application", "runtime", "output", ComponentTarget.Wasm32Wasi03), null!));
        Assert.Empty(stages.Calls);
    }

    [Fact]
    public void RequiresEveryCapability()
    {
        var stages = new RecordingStages();
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(null!, stages, stages, stages, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, null!, stages, stages, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, stages, null!, stages, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, stages, stages, null!, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, stages, stages, stages, null!, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, stages, stages, stages, stages, null!, stages, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, stages, stages, stages, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), null!, stages));
        Assert.Throws<ArgumentNullException>(() => new RawModuleLinkExecution(stages, stages, stages, stages, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, null!));
        Assert.Empty(stages.Calls);
    }

    [Fact]
    public void RejectsUnknownModeBeforeCreatingSupportModules()
    {
        var stages = new RecordingStages();
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateExecution(stages).Run(
            new("application", "runtime", "output", ComponentTarget.Wasm32Wasi03,
                (FinalWasmOptimization)255), CreateWorkspace(stages)));
        Assert.Equal(["delete"], stages.Calls);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheMergeRemovesOnlyPlannedInternalExportsBeforeOptimization(FinalWasmOptimization optimization)
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm64Wasi03, optimization)
        {
            InternalRuntimeExports = [new("native", 0), new("__heap_base", 3)],
            InternalApplicationExports = [new("callback", 0)],
        };
        CreateExecution(stages).Run(request, CreateWorkspace(stages));
        Assert.Equal(["environment", "merge", "snapshot", "optimize", "publish", "delete"], stages.Calls);
        Assert.Null(stages.Merge!.Exports!.ComponentPrefix);
        Assert.Equal(
            request.InternalRuntimeExports.AddRange(
                request.InternalApplicationExports),
            stages.Merge.Exports.RemovedExports);
        Assert.Equal(Path.Combine("temporary", "sanitized.wasm"), stages.Merge.OutputPath);
        Assert.Equal(Intermediates, stages.Merge.Intermediates);
        // Below O1 nothing reads hints, so the merge keeps none.
        var hints = optimization == FinalWasmOptimization.None
            ? WasmInlineAnnotationSelection.Remove : WasmInlineAnnotationSelection.Preserve;
        Assert.Equal(hints, stages.Merge.ApplicationInlineAnnotations);
        Assert.Equal((Path.Combine("temporary", "sanitized.wasm"), request.Target, false, false), stages.Snapshot);
        Assert.Equal((Path.Combine("temporary", "sanitized.wasm"), "linked", request.Target, optimization), stages.Optimization);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsUninitializedRemovalFactsBeforeCallingAnyStage(
        bool runtimeFacts)
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
        {
            InternalRuntimeExports = runtimeFacts ? default : [],
            InternalApplicationExports = runtimeFacts ? [] : default,
        };
        Assert.Throws<NetWasm.Compiler.Core.CompilerException>(() => CreateExecution(stages).Run(request, CreateWorkspace(stages)));
        Assert.Empty(stages.Calls);
    }

    // Code splitting: each lazily loaded piece is optimized with the linked module's settings, and moved to its own output
    // after the linked module.
    [Fact]
    public void OptimizesEachPieceAsTheLinkedModuleAndPublishesItAfterIt()
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
        {
            Pieces = [new("app.editor.lazy.wasm", "out.editor.lazy.wasm"), new("app.reports.lazy.wasm", "out.reports.lazy.wasm")],
        };
        CreateExecution(stages).Run(request, CreateWorkspace(stages));
        Assert.Equal(["environment", "merge", "snapshot", "optimize", "optimize", "optimize", "publish", "publish", "publish", "delete"],
            stages.Calls);
        Assert.Equal(("app.reports.lazy.wasm", Path.Combine("temporary", "piece-1.wasm"), request.Target,
            FinalWasmOptimization.Oz), stages.Optimization);
        Assert.True(stages.MergeSimilarFunctions);
        Assert.Equal((Path.Combine("temporary", "piece-1.wasm"), "out.reports.lazy.wasm"), stages.Publication);
    }

    [Fact]
    public void AHostsModuleAndPiecesGetOneBuildId()
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
        {
            HostInterface = new("interop.json", "1.0"),
            Pieces = [new("app.editor.lazy.wasm", "out.editor.lazy.wasm")],
        };
        CreateExecution(stages).Run(request, CreateWorkspace(stages));
        Assert.Equal(["environment", "merge", "snapshot", "optimize", "interface", "optimize", "build", "publish", "publish", "delete"],
            stages.Calls);
        Assert.Equal("linked", stages.Build?.Module);
        Assert.Equal([Path.Combine("temporary", "piece-0.wasm")], stages.Build!.Value.Pieces);
    }

    [Fact]
    public void RejectsUninitializedPiecesBeforeCallingAnyStage()
    {
        var stages = new RecordingStages();
        var request = new RawModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
        {
            Pieces = default,
        };
        Assert.Throws<NetWasm.Compiler.Core.CompilerException>(() => CreateExecution(stages).Run(request, CreateWorkspace(stages)));
        Assert.Empty(stages.Calls);
    }

    private static IRawModuleLinkExecution CreateExecution(RecordingStages stages) =>
        Assert.IsAssignableFrom<IRawModuleLinkExecution>(new RawModuleLinkExecution(stages, stages, stages, stages, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()), stages, stages));

    private static ComponentPackageWorkspace CreateWorkspace(RecordingStages stages) =>
        new(stages, "temporary", "linked", "embedded", "unstripped", "component");

    private sealed class RecordingStages : IEmscriptenEnvironmentShimWriter,
        IComponentCoreModuleMergeRunner, IStartupSnapshotEvaluator, IComponentCoreModuleOptimizer, IFileMover, IDirectoryDeleter,
        IModuleInterfaceSectionWriter, IModuleBuildSectionWriter
    {
        public List<string> Calls { get; } = [];
        public string? FailingStage { get; init; }
        public InvalidOperationException Failure { get; } = new();
        public (string, ComponentTarget)? Environment { get; private set; }
        public ComponentCoreModuleMergeRequest? Merge { get; private set; }
        public (string, string, ComponentTarget, FinalWasmOptimization)? Optimization { get; private set; }
        public bool? Converge { get; private set; }
        public bool? MergeSimilarFunctions { get; private set; }
        public bool? RelaxedSimd { get; private set; }
        public LoopBranchLayoutPolicy? LoopBranchLayout { get; private set; }
        public CommutativeOperandOrderPolicy? CommutativeOperandOrder { get; private set; }
        public LoopValueHoldingPolicy? LoopValueHolding { get; private set; }
        public bool? LowMemoryUnused { get; private set; }
        public (string, string)? Publication { get; private set; }
        public string? DeletedDirectory { get; private set; }

        public void Write(string outputPath, ComponentTarget target)
        {
            Enter("environment");
            Environment = (outputPath, target);
        }

        public void Run(ComponentCoreModuleMergeRequest request)
        {
            Enter("merge");
            Merge = request;
        }

        public (string, ComponentTarget, bool, bool)? Snapshot { get; private set; }

        public void Evaluate(string modulePath, ComponentTarget target, bool keepNames, bool relaxedSimd)
        {
            Enter("snapshot");
            Snapshot = (modulePath, target, keepNames, relaxedSimd);
        }

        public void Optimize(
            string inputPath,
            string outputPath,
            ComponentTarget target,
            FinalWasmOptimization optimization,
            bool converge,
            bool lowMemoryUnused,
            bool keepNames,
            bool mergeSimilarFunctions,
            LoopBranchLayoutPolicy loopBranchLayout,
            CommutativeOperandOrderPolicy commutativeOperandOrder,
            LoopValueHoldingPolicy loopValueHolding,
            bool relaxedSimd,
            bool functionEffects)
        {
            RelaxedSimd = relaxedSimd;
            LoopBranchLayout = loopBranchLayout;
            CommutativeOperandOrder = commutativeOperandOrder;
            LoopValueHolding = loopValueHolding;
            Enter("optimize");
            Optimization = (inputPath, outputPath, target, optimization);
            Converge = converge;
            MergeSimilarFunctions = mergeSimilarFunctions;
            LowMemoryUnused = lowMemoryUnused;
        }

        public void Move(string sourcePath, string destinationPath)
        {
            Enter("publish");
            Publication = (sourcePath, destinationPath);
        }

        public (string, ModuleHostInterface)? Interface { get; private set; }

        public void Write(string modulePath, ModuleHostInterface host)
        {
            Enter("interface");
            Interface = (modulePath, host);
        }

        public (string Module, ImmutableArray<string> Pieces)? Build { get; private set; }

        public void Write(string modulePath, ImmutableArray<string> piecePaths)
        {
            Enter("build");
            Build = (modulePath, piecePaths);
        }

        public void Delete(string path)
        {
            Calls.Add("delete");
            DeletedDirectory = path;
        }

        private void Enter(string stage)
        {
            Calls.Add(stage);
            if (stage == FailingStage) throw Failure;
        }
    }
}
