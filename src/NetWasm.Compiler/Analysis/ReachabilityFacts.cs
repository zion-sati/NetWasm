// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Analysis;

// TypeName is the exception the kind's getter allocates: null for a kind that stops the program
// (RuntimeExceptionGetters.Stops), which allocates none.
internal sealed record ReachabilityExceptionRequirement(
    ManagedExceptionKind Kind,
    string? TypeName);

internal sealed record ReachabilityMethodReference(
    CilOperation Operation,
    MethodInstanceModel Method);

internal sealed record ReachabilityEntityReference(
    CilOperation Operation,
    EntityKey Entity);

internal sealed record ReachabilityDispatch(
    string Key,
    DispatchDeclaration Declaration);

internal sealed record ReachabilityInstructionAnalysis(
    ImmutableArray<CliTypeIdentity> RuntimeTypes,
    ImmutableArray<CliTypeIdentity> ConstructedTypes,
    ImmutableArray<CliTypeIdentity> AllocatedTypes,
    ImmutableArray<EntityKey> Types,
    ImmutableArray<string> Strings,
    ImmutableArray<ReachabilityMethodReference> Methods,
    ImmutableArray<ReachabilityEntityReference> Entities,
    ImmutableArray<FieldInstanceModel> Fields,
    ImmutableArray<ReachabilityDispatch> Dispatches,
    ImmutableArray<MethodInstanceModel> CallableMethods,
    ImmutableArray<ManagedCallSite> CallSites)
{
    // Of the run-time types, those whose Type object the instructions can make; the others they only name, as a type
    // test does (OperandTypeObjectClassifier).
    public ImmutableArray<CliTypeIdentity> TypeObjects { get; init; } = [];

    public ImmutableArray<MethodInstanceModel> MethodDescriptors { get; init; } = [];

    public ImmutableArray<FieldInstanceModel> FieldDescriptors { get; init; } = [];

    public ImmutableArray<MethodInstanceModel> NativeCallbacks { get; init; } = [];

    public bool RequiresTypeFacts { get; init; }

    public bool RequiresGenericArguments { get; init; }

    public bool RequiresDeclaringTypes { get; init; }

    public bool RequiresGenericDefinitions { get; init; }

    public bool RequiresAssemblies { get; init; }

    public bool RequiresElementTypes { get; init; }

    public bool RequiresNullableUnderlyingTypes { get; init; }

    public bool RequiresTypeAttributes { get; init; }

    public bool RequiresInterfaces { get; init; }

    public bool RequiresMemberNames { get; init; }
    public bool RequiresManifestResources { get; init; }
    public bool RequiresAssemblyNames { get; init; }
    public bool RequiresAssemblyEnumeration { get; init; }

    // The generic definitions the instructions look an instantiation of up (Type.FindConstructedType), and whether they look
    // one up whose definition they do not name.
    public ImmutableArray<CliTypeIdentity> LookedUpDefinitions { get; init; } = [];

    public bool LooksUpUnknownDefinition { get; init; }

    // The facts of each group a partitioned request named, in group order (ReachabilityInstructionRequest.Groups); these
    // facts are the part outside every group.
    public ImmutableArray<ReachabilityInstructionAnalysis> Guarded { get; init; } = [];
}

internal sealed record ReachableMethodAnalysis(
    MethodInstanceModel Method,
    ManagedMethodBody Body,
    ImmutableArray<EntityKey> CatchTypes,
    ImmutableArray<ReachabilityExceptionRequirement> Exceptions,
    ReachabilityInstructionAnalysis Instructions)
{
    // What the method adds to the whole program, fingerprinted by the worker that analyzed it
    // (ReachableMethodAnalyzer, which makes every analysis).
    public NetWasm.Compiler.Metadata.Inputs.InputFingerprint Contribution { get; init; }

    // The exception regions whose handlers can run: those whose try holds reachable code. Only their catch types are
    // tested, so only theirs are reached.
    public required ImmutableArray<CilExceptionRegion> ReachableRegions { get; init; }

    // Types the method constructs before managed optimization that its optimized body no longer does (an unused
    // allocation removed, say). They are not reached, but their required dependencies are validated, so a build
    // rejects at every optimization level what it rejects without optimization.
    public ImmutableArray<CliTypeIdentity> RequiredTypes { get; init; } = [];

    // A body a whole-program reduction rewrote that the method optimizer ran over again: inlining renumbers its
    // instructions and can put a callee's dispatched calls where the method's own were, so the receiver flow's later
    // builds do not replay the first build's admissions into it (ClosureReceiverFlow.SiteAdmissions).
    public bool OptimizedAgain { get; init; }

    // The items it adds to the program that the compile keeps (IMethodItemFingerprinter).
    public ImmutableArray<Metadata.Inputs.InputFingerprint> Items { get; init; } = [];

    // The comparisons with typeof(X) the body makes, each with the facts of its typeof and of the code its equal edge
    // guards, which the closure applies once X's Type object can exist (TypeSwitches.TypeSwitchPartition).
    public ImmutableArray<TypeSwitches.TypeSwitchGroup> TypeSwitchGroups { get; init; } = [];

    // The group of each instruction a comparison guards, by offset.
    public ImmutableDictionary<int, int> TypeSwitchOffsets { get; init; } = ImmutableDictionary<int, int>.Empty;
}

internal sealed record ReachabilityImportAnalysis(
    bool IsHandled,
    ImmutableArray<CliTypeIdentity> ConstructedTypes,
    ImmutableArray<CliTypeIdentity> AllocatedTypes,
    ImmutableArray<EntityKey> Types,
    ImmutableArray<FieldInstanceModel> Fields,
    ImmutableArray<MethodInstanceModel> EnqueuedMethods,
    ImmutableArray<ReachabilityExceptionRequirement> Exceptions,
    MethodDefinitionModel? JavaScriptImport,
    MethodDefinitionModel? WitImport,
    ImmutableArray<HostCallbackDeclaration> HostCallbacks,
    JavaScriptAsyncMethodBinding? JavaScriptAsyncBinding)
{
    public ImmutableArray<EnumMetadataRequirement> EnumMetadataRequirements { get; init; } = [];

    // CoreLib's conversions, by name, of the values a JavaScript boundary converts.
    public ImmutableDictionary<string, MethodInstanceModel> Conversions { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;

    // The method is a [JSExport] the program exports, whose exception may go back to JavaScript.
    public bool JavaScriptExportBoundary { get; init; }
}
