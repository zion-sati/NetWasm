// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.ManagedExecutables;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class ComponentCoreModuleLinkExecutionTests
{
    [Fact]
    public void ResolvesOnceAndForwardsEffectiveSettingsWithoutReinterpretingPreset()
    {
        var stages = new RecordingStages();
        var resolver = new RecordingSettingsResolver();
        var options = new WasmOptimizationOverrides(ManagedInliningHints.Preserve);
        var request = new ComponentCoreModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03)
        { OptimizationOverrides = options };
        var execution = Assert.IsAssignableFrom<IComponentCoreModuleLinkExecution>(new ComponentCoreModuleLinkExecution(
            stages, stages, stages, stages, stages, stages, resolver));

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

    // A Debug build keeps its names through the merge and the optimizer; a product build keeps none.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DebugInformationKeepsNamesThroughMergeAndOptimizer(bool debugInfo)
    {
        var stages = new RecordingStages();
        var request = new ComponentCoreModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03,
            Optimization: FinalWasmOptimization.O0)
        { DebugInformation = debugInfo ? new() : null };

        CreateExecution(stages).Run(request, CreateWorkspace(stages));

        Assert.Equal(debugInfo, stages.Merge!.KeepNames);
        Assert.Equal(debugInfo, stages.KeepNames);
    }

    [Fact]
    public void InvalidOverrideDisposesWorkspaceWithoutStartingLinkWork()
    {
        var stages = new RecordingStages();
        var request = new ComponentCoreModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03,
            Optimization: FinalWasmOptimization.None)
        { OptimizationOverrides = new(ManagedInliningHints.Preserve) };
        Assert.Throws<ArgumentException>(() => CreateExecution(stages).Run(request, CreateWorkspace(stages)));
        Assert.Equal(["delete:environment", "delete:host", "delete:adapter", "delete:merged", "delete:sanitized",
            "delete:runtime-sanitized"], stages.Calls);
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
    [InlineData("wasm32", false)]
    [InlineData("wasm64", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", true)]
    public void LinksThroughCapabilitiesAndReleasesOnlyOwnedModules(string width, bool managed)
    {
        var stages = new RecordingStages();
        var target = width == "wasm64" ? ComponentTarget.Wasm64Wasi03 : ComponentTarget.Wasm32Wasi03;
        var entry = managed ? new ManagedExecutableEntryPointAbi(
            ManagedExecutableParameterShape.StringArray, ManagedExecutableReturnShape.ExitCode) : null;
        var request = new ComponentCoreModuleLinkRequest("application", "runtime", "output", target, entry);

        CreateExecution(stages).Run(request, CreateWorkspace(stages));

        var expected = new List<string> { "environment" };
        if (managed) expected.AddRange(["host", "adapter"]);
        expected.AddRange(["merge", "snapshot", "optimize", "delete:environment",
            "delete:host", "delete:adapter", "delete:merged", "delete:sanitized", "delete:runtime-sanitized"]);
        Assert.Equal(expected, stages.Calls);
        Assert.Equal(("environment", target), stages.Environment);
        // The inputs merge as they are, with Oz's hint selections, keeping only the canonical ABI.
        Assert.Equal(new ComponentCoreModuleMergeRequest(
            "application", "runtime", "environment", "sanitized", target,
            managed ? "host" : null, managed ? "adapter" : null)
        {
            ApplicationInlineAnnotations = WasmInlineAnnotationSelection.Preserve,
            RuntimeInlineAnnotations = WasmInlineAnnotationSelection.SizeAware,
            Exports = stages.Merge!.Exports,
            Intermediates = new("sanitized", "runtime-sanitized", "merged"),
        }, stages.Merge);
        Assert.Equal(width == "wasm64" ? "cm64p2" : "cm32p2", stages.Merge.Exports!.ComponentPrefix);
        Assert.Empty(stages.Merge.Exports.RemovedExports);
        // `wasm-tools component new` reads the runtime's component types from the merged module.
        Assert.True(stages.Merge.KeepComponentTypes);
        Assert.Equal(("sanitized", target, false, false), stages.Snapshot);
        Assert.Equal(("sanitized", "output", target, FinalWasmOptimization.Oz),
            stages.Optimization);
        Assert.Equal(managed ? new NetWasmHostComponentShimRequest("host", target) : null, stages.Host);
        Assert.Equal(managed ? new ManagedExecutableComponentAdapterRequest("adapter", target, entry!) : null,
            stages.Adapter);
    }

    [Fact]
    public void MergeFailureReleasesWorkspaceWithoutOptimization()
    {
        var failure = new InvalidOperationException("merge failure");
        var stages = new RecordingStages { MergeFailure = failure };

        var observed = Assert.Throws<InvalidOperationException>(() => CreateExecution(stages).Run(
            new ComponentCoreModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03),
            CreateWorkspace(stages)));

        Assert.Same(failure, observed);
        Assert.Equal(["environment", "merge", "delete:environment", "delete:host",
            "delete:adapter", "delete:merged", "delete:sanitized", "delete:runtime-sanitized"], stages.Calls);
        Assert.Null(stages.Optimization);
    }

    [Fact]
    public void RejectsMissingInputsBeforeInvokingCapabilities()
    {
        var stages = new RecordingStages();
        var execution = CreateExecution(stages);
        Assert.Throws<ArgumentNullException>(() => execution.Run(null!, CreateWorkspace(stages)));
        Assert.Throws<ArgumentNullException>(() => execution.Run(
            new ComponentCoreModuleLinkRequest("application", "runtime", "output", ComponentTarget.Wasm32Wasi03),
            null!));
        Assert.Empty(stages.Calls);
    }

    [Fact]
    public void RequiresTheSettingsResolverBeforeExecution()
    {
        var stages = new RecordingStages();
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleLinkExecution(
            stages, stages, stages, stages, stages, stages, null!));
        Assert.Throws<ArgumentNullException>(() => new ComponentCoreModuleLinkExecution(
            stages, stages, stages, stages, null!, stages, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())));
        Assert.Empty(stages.Calls);
    }

    [Fact]
    public void RejectsUnknownModeBeforeCreatingSupportModules()
    {
        var stages = new RecordingStages();
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateExecution(stages).Run(
            new("application", "runtime", "output", ComponentTarget.Wasm32Wasi03,
                Optimization: (FinalWasmOptimization)255), CreateWorkspace(stages)));
        Assert.Equal(["delete:environment", "delete:host", "delete:adapter", "delete:merged", "delete:sanitized",
            "delete:runtime-sanitized"], stages.Calls);
    }

    private static IComponentCoreModuleLinkExecution CreateExecution(RecordingStages stages) =>
        Assert.IsAssignableFrom<IComponentCoreModuleLinkExecution>(
            new ComponentCoreModuleLinkExecution(stages, stages, stages, stages, stages, stages,
                new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())));

    private static ComponentCoreModuleWorkspace CreateWorkspace(RecordingStages stages) =>
        new(stages, "environment", "host", "adapter", "merged", "sanitized", "runtime-sanitized");

    private sealed class RecordingStages : IComponentCoreModuleMergeRunner,
        IEmscriptenEnvironmentShimWriter, INetWasmHostComponentShimWriter,
        IManagedExecutableComponentAdapterWriter, IStartupSnapshotEvaluator, IComponentCoreModuleOptimizer, IFileDeleter
    {
        public List<string> Calls { get; } = [];
        public Exception? MergeFailure { get; init; }
        public (string, ComponentTarget)? Environment { get; private set; }
        public ComponentCoreModuleMergeRequest? Merge { get; private set; }
        public NetWasmHostComponentShimRequest? Host { get; private set; }
        public ManagedExecutableComponentAdapterRequest? Adapter { get; private set; }
        public (string, string, ComponentTarget, FinalWasmOptimization)? Optimization { get; private set; }
        public bool? Converge { get; private set; }
        public bool? MergeSimilarFunctions { get; private set; }
        public bool? RelaxedSimd { get; private set; }
        public LoopBranchLayoutPolicy? LoopBranchLayout { get; private set; }
        public CommutativeOperandOrderPolicy? CommutativeOperandOrder { get; private set; }
        public LoopValueHoldingPolicy? LoopValueHolding { get; private set; }
        public bool? LowMemoryUnused { get; private set; }
        public bool? KeepNames { get; private set; }

        public void Write(string outputPath, ComponentTarget target)
        {
            Calls.Add("environment");
            Environment = (outputPath, target);
        }

        public void Write(NetWasmHostComponentShimRequest request)
        {
            Calls.Add("host");
            Host = request;
        }

        public void Write(ManagedExecutableComponentAdapterRequest request)
        {
            Calls.Add("adapter");
            Adapter = request;
        }

        public void Run(ComponentCoreModuleMergeRequest request)
        {
            Calls.Add("merge");
            Merge = request;
            if (MergeFailure is not null) throw MergeFailure;
        }

        public (string, ComponentTarget, bool, bool)? Snapshot { get; private set; }

        public void Evaluate(string modulePath, ComponentTarget target, bool keepNames, bool relaxedSimd)
        {
            Calls.Add("snapshot");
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
            Calls.Add("optimize");
            Optimization = (inputPath, outputPath, target, optimization);
            Converge = converge;
            MergeSimilarFunctions = mergeSimilarFunctions;
            LowMemoryUnused = lowMemoryUnused;
            KeepNames = keepNames;
        }

        public void Delete(string path) => Calls.Add("delete:" + path);
    }
}
