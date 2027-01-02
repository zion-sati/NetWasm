// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Extensions.Logging;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Wasm.Emission;

public sealed record WasmManagedMethodEmissionMetric(
    string Identity,
    int WasmInstructionCount,
    int WasmBodyBytes,
    long CompileDurationTicks,
    long? PeakObservedManagedMemoryBytes,
    ImmutableDictionary<int, int> OriginalBlockEmissionCounts);

public sealed record WasmStackTraceSymbol(int Id, string Name);

public sealed record WasmSourceLocation(
    int Offset,
    string? Document,
    int StartLine);

public sealed record WasmNativeCallbackDescriptor(
    string NativeSymbol,
    string RuntimeImportSymbol,
    string ApplicationExportName,
    string? RuntimeGetterExportName,
    ImmutableArray<WasmValueType> Parameters,
    WasmValueType? ReturnType);

public sealed record WasmNativeCallbackSupportArtifact(
    byte[] ObjectBytes,
    string Sha256,
    ImmutableArray<WasmNativeCallbackDescriptor> Callbacks,
    ImmutableArray<string> TemporaryApplicationExports,
    ImmutableArray<string> TemporaryRuntimeExports)
{
    // The unmanaged calli trampolines the object defines (issue 226), which follow the
    // callback getters among the temporary runtime exports.
    public ImmutableArray<string> Trampolines { get; init; } = [];

    // The trampolines that ask whether a pointer is a managed delegate's. After the native link, native code's own
    // indirect calls with their signatures go through them.
    public ImmutableArray<string> AskingTrampolines { get; init; } = [];
}

public sealed record WasmModuleEmissionResult(
    byte[] Module,
    int StaticDataEnd,
    ImmutableArray<WasmManagedMethodEmissionMetric> ManagedMethodMetrics = default,
    ImmutableArray<WasmStackTraceSymbol> StackTraceSymbols = default)
{
    public ImmutableArray<WasmFunctionImport> FunctionImports { get; init; } = [];
    public ImmutableArray<WasmNativeImport> NativeImports { get; init; } = [];
    // The functions [WasmImportLinkage] imports name; the host supplies them unchanged.
    public ImmutableArray<HostImportIdentity> UnchangedImports { get; init; } = [];
    public ImmutableArray<string> RuntimeFeatures { get; init; } = [];
    public WasmNativeCallbackSupportArtifact? NativeCallbackSupport { get; init; }
    // The first elements of a barebones module's function table, which the program's own functions take; element 0 is empty.
    public int FunctionTableSize { get; init; } = 1;
    // WasmEmissionRequest.BarebonesExceptions.
    public bool BarebonesExceptions { get; init; }
    // Binds the module to its symbols sidecars (issue 225).
    public string BuildId { get; init; } = "";
    // Which function each method compiled to, for code splitting to cut the module by method
    // (docs/code-splitting.md).
    internal Planning.FunctionIndexMap? FunctionIndices { get; init; }

    // What the module of a hot-reload build is made of; none in another.
    internal Results.ModuleParts? Parts { get; init; }

    // The functions the module has, imported ones included.
    internal int FunctionCount { get; init; }
}

internal interface IWasmModuleEmitter
{
    WasmModuleEmissionResult Emit(WasmModuleTarget target);
}

public interface IWasmModuleEmitterFactory
{
    WasmModuleEmissionResult Emit(
        ITypeRepository types,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        IMethodRepository methods,
        ISymbolFormatter symbols,
        ITypeClassifier typeClassifier,
        IRuntimeIntrinsicRegistry intrinsics,
        ITargetLayout targetLayout,
        IValueLayoutProvider valueLayouts,
        ITypeLayoutProvider typeLayouts,
        IInstanceFieldLayoutProvider instanceFields,
        IStaticFieldLayoutProvider staticFields,
        IStaticDataLayout staticData,
        IMemberDescriptorLayout memberDescriptors,
        IRuntimeObjectLayout runtimeObjects,
        IManagedExceptionObjectProvider exceptionObjects,
        ITypeDescriptorSource typeDescriptors,
        WasmEmissionRequest request);
}

public sealed class WasmModuleEmitterFactory(
    ILogger<WasmModuleEmitterFactory>? logger,
    IManagedLayoutForkSourceFactory? layoutForks,
    CompilerParallelism? parallelism,
    NetWasm.Compiler.Wasm.ModuleEncoding.IWasmFunctionLimitValidator? functionLimits = null) : IWasmModuleEmitterFactory
{
    // Keep the constructor signature shipped in 0.2.3 for existing consumers.
    public WasmModuleEmitterFactory(
        ILogger<WasmModuleEmitterFactory>? logger = null)
        : this(logger, null, null) { }

    public WasmModuleEmissionResult Emit(
        ITypeRepository types,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        IMethodRepository methods,
        ISymbolFormatter symbols,
        ITypeClassifier typeClassifier,
        IRuntimeIntrinsicRegistry intrinsics,
        ITargetLayout targetLayout,
        IValueLayoutProvider valueLayouts,
        ITypeLayoutProvider typeLayouts,
        IInstanceFieldLayoutProvider instanceFields,
        IStaticFieldLayoutProvider staticFields,
        IStaticDataLayout staticData,
        IMemberDescriptorLayout memberDescriptors,
        IRuntimeObjectLayout runtimeObjects,
        IManagedExceptionObjectProvider exceptionObjects,
        ITypeDescriptorSource typeDescriptors,
        WasmEmissionRequest request)
    {
        var workerCount = SelectWorkerCount(
            OperatingSystem.IsBrowser(), parallelism);
        // Workers emit bodies side by side; compiled units are restored and recorded by
        // workers, so a compile that keeps them uses one even without parallelism.
        var forks = (workerCount > 1 || request.CompiledUnits is not null) && layoutForks is not null
            ? layoutForks.Create(targetLayout, types, typeDefinitions, fields)
            : null;
        return WasmModuleEmissionCompositionRoot.Emit(
            types,
            typeDefinitions,
            fields,
            methods,
            symbols,
            typeClassifier,
            intrinsics,
            targetLayout,
            valueLayouts,
            typeLayouts,
            instanceFields,
            staticFields,
            staticData,
            memberDescriptors,
            runtimeObjects,
            exceptionObjects,
            typeDescriptors,
            request,
            logger ?? NullLogger<WasmModuleEmitterFactory>.Instance,
            forks,
            workerCount,
            functionLimits);
    }

    internal static int SelectWorkerCount(
        bool browserHost, CompilerParallelism? parallelism) => browserHost
        ? 1
        : parallelism?.WorkerCount ?? 1;
}
