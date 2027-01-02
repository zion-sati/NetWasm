// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission;

public enum WasmModuleProfile
{
    CoreApplication,
    ComponentCoreModule
}

public enum WasmEntryPointProfile
{
    Internal,
    Process,
    None
}

public sealed record WasmEmissionRequest(
    MethodDefinitionModel? EntryPoint,
    IReadOnlyDictionary<EntityKey, StructuredMethod> Methods,
    IReadOnlyDictionary<EntityKey, MethodRootMap> RootMaps,
    IReadOnlyList<EntityKey> StaticInitializers,
    IReadOnlyDictionary<string, EntityKey> RequestedExports,
    IReadOnlyDictionary<string, StructuredMethod> ConstructedMethods,
    IReadOnlyDictionary<string, MethodInstanceModel> MethodInstances,
    IReadOnlyDictionary<string, MethodRootMap> ConstructedRootMaps,
    IReadOnlyList<string> ConstructedStaticInitializers,
    IReadOnlyDictionary<string, DispatchCallSiteModel> DispatchCallSites,
    IReadOnlyDictionary<string, TypeTestSiteModel> TypeTestSites,
    IReadOnlyDictionary<string, MethodInstanceModel> CallableMethods,
    ImmutableArray<CliTypeIdentity> DelegateTypes,
    ImmutableArray<MethodDefinitionModel> JSImportMethods,
    ImmutableArray<MethodDefinitionModel> WitImportMethods,
    ImmutableArray<HostCallbackDeclaration> HostCallbacks,
    ComponentBoundaryContract ComponentContract,
    IReadOnlyDictionary<EntityKey, JavaScriptAsyncMethodBinding> JavaScriptAsyncBindings,
    bool EmitStackTrace = false,
    WasmModuleProfile ModuleProfile = WasmModuleProfile.CoreApplication,
    WasmEntryPointProfile EntryPointProfile = WasmEntryPointProfile.Process)
{
    public ImmutableArray<EntityKey> ModuleInitializers { get; init; } = [];

    // Whether the module runs the startup preflights (symbols sidecars, local time). They may wait on wasi:filesystem,
    // which only an async-typed call may do. A process entry (wasi:cli/run) runs them; any other module runs none, and
    // reads local time and symbols at first use, as a raw module does: a component's instantiation may never wait.
    internal bool RunsStartupPreflights => EntryPoint is not null && EntryPointProfile == WasmEntryPointProfile.Process;

    // Whether the program loads type names as it starts, if it reads one. A hot-reload build without a file of names does not:
    // the first edit to read a name would change how the program starts, and there is nothing to load.
    public bool PreloadsTypeNames { get; init; } = true;

    // Whether the program may wait to load its symbols files: a module with synchronous WIT exports, whose tasks may
    // never wait, reads type and method IDs instead. A JavaScript host's raw module still loads them, as its host
    // completes the read or answers that it cannot.
    internal bool LoadsSymbols => RunsStartupPreflights || UseJavaScriptExportBoundary ||
        !ComponentContract.Exports.Any(static export =>
            export.Kind is CanonicalAbiFunctionKind.Function or CanonicalAbiFunctionKind.ExportedResourceDestructor);

    // The program's sidecars; null for a compile that names none (tests of emission alone).
    public Planning.WasmSidecarRequest? Sidecars { get; init; }

    // CoreLib's conversions, by name, of the values JavaScript boundaries convert.
    public ImmutableDictionary<string, MethodInstanceModel> JavaScriptConversions { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;

    // The program builds a JSException holding a JavaScript error, so its exports offer it back to JavaScript.
    public bool ProducesJavaScriptErrors { get; init; }

    public IReadOnlyDictionary<ManagedCallSiteKey, ManagedCallSite> ManagedCallSites { get; init; } =
        ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty;

    public ImmutableArray<ManagedDelegateBinding> DelegateBindings { get; init; } = [];

    public ManagedByRefEffects ManagedByRefEffects { get; init; } =
        ManagedByRefEffects.Empty;

    public ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>
        ObjectArrayDelegateAdapters
    { get; init; } = ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>.Empty;

    public MemberExecutionPlan MemberExecution { get; init; } =
        MemberExecutionPlan.Empty;

    // The shared body each of object's virtual calls uses at its many-target sites, by declaration.
    public ImmutableDictionary<string, MethodInstanceModel> SharedObjectDispatch { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;

    // The shared arrays the program allocates and their GetType (SharedArrayShapes); null when it allocates none.
    public SharedArrayPlan? SharedArrays { get; init; }

    // What each array holds, where the program checks its array stores without a runtime.
    public ImmutableArray<Core.ArrayStores.ArrayStoreTest> ArrayStoreTests { get; init; } = [];

    public EntityKey? EntryPointArgumentFactory { get; init; }
    // CoreLib's process-exit method, which the process entry calls after Main.
    public EntityKey? EntryPointExit { get; init; }

    public bool CollectManagedMethodMemoryMetrics { get; init; }

    public IReadOnlyDictionary<string, MethodInstanceModel> NativeCallbacks { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;

    public IReadOnlySet<string> AddressedNativeCallbacks { get; init; } =
        ImmutableHashSet<string>.Empty;

    public bool UseJavaScriptExportBoundary { get; init; }

    public bool StructuredDiagnostics { get; init; }

    // The program's collector has generations: every store of a reference into memory is followed by its
    // write barrier.
    public bool ReferenceWriteBarrier { get; init; }

    public bool EnableAddressTakenAggregatePromotion { get; init; }
    public bool EnableAggregateReferenceLanes { get; init; }

    // Disabled places no frames in branch arms; SizeAware places them only where no code is copied; Speed also
    // copies a straight-line tail into both arms.
    public BranchPrefixDuplicationPolicy BranchPrefixDuplication { get; init; }

    public bool EnableArrayMetadataCaching { get; init; }
    public bool HoistArrayNullChecks { get; init; }
    public LoopRotationPolicy LoopRotation { get; init; }
    public bool EliminateArrayStoreChecks { get; init; }
    // Whether each check a proof removed is emitted and stops the program if it fails (ProofVerificationRequestFactory).
    public bool VerifyProofs { get; init; }
    // Whether the runtime checks each access to memory before the program makes it (MemoryAccessInstrumenter).
    public bool CheckAccesses { get; init; }
    public ScalarCallPreservationPolicy ScalarCallPreservation { get; init; }
    public bool InlineSmallBlockOperations { get; init; }
    // Vector operations whose contract lets the result depend on the hardware use the relaxed SIMD instructions.
    public bool RelaxedSimd { get; init; }
    // One-dimensional array elements are addressed at their inline offset.
    public bool InlineArrayData { get; init; }
    // Objects of known layout are allocated through allocate_object, which the
    // runtime inlines.
    public bool InlineObjectAllocation { get; init; }
    // Whether the program reaches a protected block with a filter: without one, no first pass runs filters, so a catch
    // never makes itself known to it.
    public bool ReachesFilters { get; init; } = true;
    // Whether the program reaches code that creates an array with lower bounds: without it, every array's are zero.
    public bool CreatesBoundedArrays { get; init; } = true;
    // Each delegate type's multicast function dispatches its entries itself rather than
    // calling the type's invoke function.
    public bool InlineMulticastDispatch { get; init; }
    // Each function's failed checks outside a try_table branch to one block per exception kind, which calls that
    // kind's throw function with no argument (ImplicitThrowFolder).
    public bool FoldImplicitThrows { get; init; }
    // A function of the module throws, for the methods that do; without it, what would call it traps instead.
    public bool DefinesThrowFunction { get; init; } = true;
    // An entry the host calls again and again asks whether the runtime has anything to do before it calls it, and one whose
    // method does nothing calls nothing. An edit's build cannot have it: it emits the edited method and keeps the entries.
    public bool TestEntries { get; init; }
    // The module notes when its runtime has started, and a native callback that the host calls before then stops the program.
    public bool ReservesCallbackReadiness { get; init; } = true;
    // The module has no runtime: its failed checks trap rather than throw, its frames are on a stack of its own, it imports
    // only what the program declares, and nothing collects its references (CompilerOptions.Barebones).
    public bool Barebones { get; init; }
    // Such a module throws exceptions of its own: its catches and clean-ups run.
    public bool BarebonesExceptions { get; init; }
    // Each await's suspension runs in a function of its own, which its method calls (WasmFunctionOutliner). The lowering
    // marks the suspensions under the same policy (RuntimeAsyncLowering.MarksSuspendPaths); without it, no body calls
    // the marker.
    public bool OutlineSuspendPaths { get; init; }
    // What the module sets aside for patches of the running program; nothing outside a hot-reload build.
    public PatchReserve PatchReserve { get; init; } = PatchReserve.None;

    // The numbers of the running program the module takes the place of; none for one that starts by itself.
    public ProgramNumbers Numbers { get; init; } = ProgramNumbers.None;

    // The type IDs the runtime sets up room for, zero included; none for just those the program registers.
    public int? TypeCapacity { get; init; }

    // The types runtime setup registers, of every kind.
    public int RegisteredTypeCount { get; init; }
    // The build evaluates runtime setup and ships the memory it leaves behind (StartupSnapshotPolicy): the module exports
    // setup for the build, and its entries resume from it.
    public bool SnapshotStartup { get; init; }
    // This compile's compiled units, opened by the pipeline; null leaves units off.
    internal NetWasm.Compiler.Wasm.Units.CompiledUnitState? CompiledUnits { get; init; }

    public ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>
        SourceLocations
    { get; init; } =
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty;

    public static WasmEmissionRequest Create(
        MethodDefinitionModel? entryPoint,
        IReadOnlyDictionary<EntityKey, StructuredMethod> methods,
        IReadOnlyDictionary<EntityKey, MethodRootMap> rootMaps,
        IReadOnlyList<EntityKey> staticInitializers,
        IReadOnlyDictionary<string, EntityKey> requestedExports,
        IReadOnlyDictionary<string, StructuredMethod>? constructedMethods = null,
        IReadOnlyDictionary<string, MethodInstanceModel>? methodInstances = null,
        IReadOnlyDictionary<string, MethodRootMap>? constructedRootMaps = null,
        IReadOnlyList<string>? constructedStaticInitializers = null,
        IReadOnlyDictionary<string, DispatchCallSiteModel>? dispatchCallSites = null,
        IReadOnlyDictionary<string, TypeTestSiteModel>? typeTestSites = null,
        IReadOnlyDictionary<string, MethodInstanceModel>? callableMethods = null,
        ImmutableArray<CliTypeIdentity> delegateTypes = default,
        ImmutableArray<MethodDefinitionModel> jsImportMethods = default,
        ImmutableArray<MethodDefinitionModel> witImportMethods = default,
        ImmutableArray<HostCallbackDeclaration> hostCallbacks = default,
        ComponentBoundaryContract? componentContract = null,
        IReadOnlyDictionary<EntityKey, JavaScriptAsyncMethodBinding>? javaScriptAsyncBindings = null,
        bool emitStackTrace = false,
        WasmModuleProfile moduleProfile = WasmModuleProfile.CoreApplication,
        WasmEntryPointProfile entryPointProfile = WasmEntryPointProfile.Process)
    {
        if (entryPointProfile != WasmEntryPointProfile.None)
        {
            ArgumentNullException.ThrowIfNull(entryPoint);
        }
        else if (entryPoint is not null)
        {
            throw new ArgumentException("Library modules cannot declare an entry point.", nameof(entryPoint));
        }
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(rootMaps);
        ArgumentNullException.ThrowIfNull(staticInitializers);
        ArgumentNullException.ThrowIfNull(requestedExports);
        var resolvedComponentContract = componentContract ?? ComponentBoundaryContract.Empty;
        if (moduleProfile == WasmModuleProfile.CoreApplication && !resolvedComponentContract.IsEmpty)
        {
            throw new ArgumentException("Core application modules cannot contain component adapter contracts.", nameof(componentContract));
        }

        if (moduleProfile == WasmModuleProfile.ComponentCoreModule && resolvedComponentContract.IsEmpty)
        {
            throw new ArgumentException("Component core modules require a component adapter contract.", nameof(componentContract));
        }

        return new WasmEmissionRequest(
            entryPoint,
            methods,
            rootMaps,
            staticInitializers,
            requestedExports,
            constructedMethods ?? ImmutableDictionary<string, StructuredMethod>.Empty,
            methodInstances ?? ImmutableDictionary<string, MethodInstanceModel>.Empty,
            constructedRootMaps ?? ImmutableDictionary<string, MethodRootMap>.Empty,
            constructedStaticInitializers ?? [],
            dispatchCallSites ?? ImmutableDictionary<string, DispatchCallSiteModel>.Empty,
            typeTestSites ?? ImmutableDictionary<string, TypeTestSiteModel>.Empty,
            callableMethods ?? ImmutableDictionary<string, MethodInstanceModel>.Empty,
            delegateTypes.IsDefault ? [] : delegateTypes,
            jsImportMethods.IsDefault ? [] : jsImportMethods,
            witImportMethods.IsDefault ? [] : witImportMethods,
            hostCallbacks.IsDefault ? [] : hostCallbacks,
            resolvedComponentContract,
            javaScriptAsyncBindings ??
                ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty,
            emitStackTrace,
            moduleProfile,
            entryPointProfile);
    }
}
