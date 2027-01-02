// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

// The program, layouts and collaborators the emission's actors work on.
internal static class EmissionFixtures
{
    public static readonly AssemblyIdentity App = new("App");

    public static MetadataCompilationSnapshot Snapshot { get; } = new([], App, [], [], []);

    public static CompilerOptions Options { get; } = new("memory/app.dll", [], "Entry", "Run", []);

    public static CompilationPreparation Preparation(ReachableProgram program, WasmOptimizationSettings? settings = null,
        params ProgramExport[] exports) => new(ComponentBoundaryContract.Empty, new(program.EntryPoint!, []), [.. exports],
        ReachabilityRoots.Empty, new(App, 0x06000008), new(App, 0x06000009), settings ?? Settings(),
        PlatformWorldCapabilities.Of(false, false, false));

    public static WasmOptimizationSettings Settings() =>
        new(FinalWasmOptimization.Oz, ManagedOptimizationMode.Size, WasmInlineAnnotationSelection.SizeAware,
            WasmInlineAnnotationSelection.SizeAware);

    public static ManagedLayoutSnapshot Layouts(params EntityKey[] preinitialized) => new(
        new([], [], [], [], new(), WasmTargetLayout.Wasm32, 0, 0, 0, 0),
        new(96, [], [], [], [], [], [], [], [], []) { PreinitializedInitializers = [.. preinitialized] });

    public static ProgramMetadataServices Services(ITypeRepository? types = null, IFieldRepository? fields = null,
        IMethodRepository? methods = null) => new(types ?? ValidationTestData.Types(), fields ?? ValidationTestData.Fields(),
        methods ?? ValidationTestData.Methods(), ValidationTestData.Symbols(), ValidationTestData.TypeClassifier(),
        Fake<ITypeDefinitionResolver>((_, _) => null), new(static () => Fake<IRuntimeIntrinsicRegistry>((_, _) => null)))
        { RemainingTypes = new HashSet<EntityKey>() };

    public static T Fake<T>(Func<MethodInfo, object?[], object?> invoke) where T : class
    {
        var fake = DispatchProxy.Create<T, CompilationPipelineExecutorTests.RecordingCapability>();
        ((CompilationPipelineExecutorTests.RecordingCapability)(object)fake).InvokeCapability = invoke;
        return fake;
    }
}

// Runs each step and keeps its name.
internal sealed class NamedSteps(List<string> names) : IAnalysisStepRecorder
{
    public T Record<T>(string step, Func<T> run)
    {
        names.Add(step);
        return run();
    }
}
