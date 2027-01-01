// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler;

public sealed record ProgramExport(string Name, EntityKey Method);

public sealed record ReachableProgram(
    MethodDefinitionModel? EntryPoint,
    ProgramDictionary<EntityKey, ManagedMethodBody> Methods,
    ProgramSet<EntityKey> Types,
    ProgramSet<EntityKey> Fields,
    ImmutableArray<EntityKey> StaticInitializers,
    ImmutableHashSet<string> StringLiterals,
    ImmutableArray<ProgramExport> Exports,
    ImmutableHashSet<EntityKey> AllocatingMethods,
    ImmutableDictionary<EntityKey, MethodRootMap> RootMaps,
    ImmutableDictionary<CliTypeIdentity, MethodInstanceModel> Finalizers,
    ImmutableHashSet<ManagedExceptionKind> ImplicitExceptions)
{
    internal IReadOnlyDictionary<string, ImmutableStack<CompilerDependencyStep>> TypeDependencyPaths { get; init; } =
        ImmutableDictionary<string, ImmutableStack<CompilerDependencyStep>>.Empty;

    // The types only allocations managed optimization removed constructed (ReachableMethodAnalysis.RequiredTypes).
    internal ImmutableHashSet<CliTypeIdentity> RemovedObjectTypes { get; init; } = [];

    // How the closure reached each host import method (WIT, JavaScript or native), by definition.
    internal ImmutableDictionary<EntityKey, ImmutableStack<CompilerDependencyStep>> ImportDependencyPaths { get; init; } =
        ImmutableDictionary<EntityKey, ImmutableStack<CompilerDependencyStep>>.Empty;

    // The writes the unwritten-field folds read every other field's loads as their defaults by, where they ran. A later
    // compile's early cutoff declines an edited method that reads a field they folded. Null where the folds did not run.
    internal Analysis.Constants.ProgramFieldWrites? FieldWrites { get; init; }

    // What the bodies name, for a program the last compile kept, whose own say little of it.
    internal UnitQueryIdentities? KeptIdentities { get; init; }

    // The compile whose units have the code of the methods a kept program has, which nothing has read again.
    internal Guid KeptUnits { get; init; }

    // The numbers of the running program this one takes the place of.
    public ProgramNumbers Numbers { get; init; } = ProgramNumbers.None;

    // The methods whose bodies the compile ran to compute a call of constants.
    internal ImmutableHashSet<EntityKey> EvaluatedMethods { get; init; } = [];

    public ImmutableHashSet<EnumMetadataRequirement> EnumMetadataRequirements { get; init; } = [];

    // Types RuntimeHelpers.GetUninitializedObject creates; empty unless it is reachable.
    public ImmutableArray<CliTypeIdentity> UninitializedObjectTypes { get; init; } = [];

    // Every closed type the program has at run time: with the allocated types, the only types a Type object can exist
    // for (a typeof, a GetType() result).
    public ImmutableHashSet<CliTypeIdentity> RuntimeTypes { get; init; } = [];

    // Of the run-time types, those whose Type object code makes from the type (a typeof, a type handle, a member
    // descriptor); the others are only named, as by a type test.
    internal ImmutableHashSet<CliTypeIdentity> TypeObjects { get; init; } = [];

    // The attribute queries the settled program's code leaves to their run-time paths, which throw
    // PlatformNotSupportedException (NW1019).
    internal ImmutableArray<NetWasm.Compiler.Analysis.Attributes.UnplannedAttributeQuery> UnplannedAttributeQueries
    {
        get;
        init;
    } = [];

    // Types that receive structure-marshalling descriptors, and whether those descriptors carry
    // field names for Marshal.OffsetOf; empty unless Marshal's structure members are reachable.
    public ImmutableArray<CliTypeIdentity> StructMarshallingTypes { get; init; } = [];

    public bool StructMarshallingFieldNames { get; init; }

    // The parameterless constructors PtrToStructure runs on structures it creates by their runtime type.
    public ImmutableDictionary<CliTypeIdentity, MethodInstanceModel> StructMarshallingConstructors { get; init; } =
        ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty;

    // The program has no runtime (CompilerOptions.Barebones): nothing collects its references or reads a type's descriptor.
    public bool Barebones { get; init; }

    // Such a program has a throw or a catch: its clean-ups run for exceptions, and it needs an engine that has them.
    public bool BarebonesExceptions { get; init; }

    public ImmutableArray<EntityKey> ModuleInitializers { get; init; } = [];

    // The listed type initializers that need no run, by initializer, with the values their fields start with: the
    // static data holds those values, and the initializers keep no check (PreinitializedTypeResolver).
    internal ImmutableDictionary<EntityKey, Analysis.Constants.PreinitializedType> PreinitializedTypes { get; init; } =
        ImmutableDictionary<EntityKey, Analysis.Constants.PreinitializedType>.Empty;

    // What each analyzed method adds to the whole program, by canonical name: an edit that
    // keeps every changed method's contribution leaves the rest of the program as it was.
    internal IReadOnlyDictionary<string, NetWasm.Compiler.Analysis.MethodContribution> MethodContributions { get; init; } =
        ImmutableDictionary<string, NetWasm.Compiler.Analysis.MethodContribution>.Empty;

    // The items any analyzed method adds to the program, in a hot-reload build; empty in any other.
    internal IReadOnlySet<Metadata.Inputs.InputFingerprint> Items { get; init; } =
        ImmutableHashSet<Metadata.Inputs.InputFingerprint>.Empty;

    // Where calls of the methods an edit may change can wait (ISuspensionCollector), in a hot-reload build; empty in any other.
    internal FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Suspensions { get; init; } =
        FrozenDictionary<string, ImmutableArray<SuspensionPoint>>.Empty;

    public IReadOnlyDictionary<ManagedCallSiteKey, ManagedCallSite> ManagedCallSites { get; init; } =
        ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty;

    public ImmutableArray<ManagedDelegateBinding> DelegateBindings { get; init; } = [];

    public ManagedByRefEffects ManagedByRefEffects { get; init; } =
        ManagedByRefEffects.Empty;

    public ProgramDictionary<string, ManagedMethodBody> ConstructedMethods { get; init; } = ProgramCollections.EmptyDictionary<string, ManagedMethodBody>();

    public ProgramDictionary<string, MethodInstanceModel> MethodInstances { get; init; } = ProgramCollections.EmptyDictionary<string, MethodInstanceModel>();

    public ImmutableHashSet<EntityKey> RuntimeTypeDefinitions { get; init; } = [];

    public ProgramSet<CliTypeIdentity> ConstructedTypes { get; init; } = ProgramCollections.EmptySet<CliTypeIdentity>();

    public ImmutableHashSet<string> ConstructedAllocatingMethods { get; init; } =
        [];

    // Of the methods that may collect, the ones that may then return to their caller: root maps publish around calls
    // to these, and around calls to the others only what a handler at the call reads.
    public ImmutableHashSet<EntityKey> ReturnsAfterCollectingMethods { get; init; } =
        [];

    public ImmutableHashSet<string> ConstructedReturnsAfterCollectingMethods { get; init; } =
        [];

    public ImmutableDictionary<string, MethodRootMap> ConstructedRootMaps { get; init; } =
        [];

    public ProgramDictionary<string, FieldInstanceModel> ConstructedFields { get; init; } = ProgramCollections.EmptyDictionary<string, FieldInstanceModel>();

    public ImmutableDictionary<string, MethodInstanceModel> MethodDescriptors { get; init; } =
        [];

    public ImmutableDictionary<string, FieldInstanceModel> FieldDescriptors { get; init; } =
        [];

    public ImmutableDictionary<string, PropertyInstanceModel> PropertyDescriptors { get; init; } =
        [];

    public ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>
        ObjectArrayDelegateAdapters
    { get; init; } = [];

    public MemberExecutionPlan MemberExecution { get; init; } =
        MemberExecutionPlan.Empty;

    public ImmutableHashSet<string> NamedMemberDescriptors { get; init; } = [];

    public bool RequiresTypeFacts { get; init; }
    // Whether the runtime type table says what each type is. Unboxing asks it for a type's number (type_shares_number) in every program that edits patch.
    public bool DescribesTypes => RequiresTypeFacts || Numbers.TakesEdits;


    public bool RequiresGenericArguments { get; init; }

    public bool RequiresDeclaringTypes { get; init; }

    public bool RequiresGenericDefinitions { get; init; }

    public bool RequiresAssemblies { get; init; }

    public bool RequiresElementTypes { get; init; }

    public bool RequiresNullableUnderlyingTypes { get; init; }

    public bool RequiresTypeAttributes { get; init; }

    public bool RequiresInterfaces { get; init; }
    public bool RequiresManifestResources { get; init; }
    public bool RequiresAssemblyNames { get; init; }
    public bool RequiresAssemblyEnumeration { get; init; }


    public ImmutableArray<string> ConstructedStaticInitializers { get; init; } = [];

    public ProgramDictionary<string, DispatchCallSiteModel> DispatchCallSites { get; init; } =
        ProgramCollections.EmptyDictionary<string, DispatchCallSiteModel>();

    // The receiver flow analysis's report, when the compile writes diagnostic artifacts.
    public Analysis.ReceiverFlow.ReceiverFlowReport? ReceiverFlow { get; init; }

    // The value set analysis's report, when the compile writes a diagnostic trace.
    internal Analysis.ValueSets.ValueSetReport? ValueSets { get; init; }

    // The shared body each of object's virtual calls uses at its many-target sites, by declaration
    // (SharedDispatchPolicy).
    public ImmutableDictionary<string, MethodInstanceModel> SharedObjectDispatch { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;

    // The shared arrays the program allocates and their GetType (SharedArrayShapes); null when it allocates none.
    public SharedArrayPlan? SharedArrays { get; init; }

    // What each array holds, in a program that checks its array stores without a runtime (ArrayStoreTestProgramBuilder).
    public ImmutableArray<Core.ArrayStores.ArrayStoreTest> ArrayStoreTests { get; init; } = [];

    public ImmutableDictionary<string, TypeTestSiteModel> TypeTestSites { get; init; } =
        [];

    // In a program that starts from the last compile's, the modules it names to JSHost.ImportAsync, as that compile found them.
    internal JSHostModuleImports? ModuleImports { get; init; }

    public ImmutableDictionary<string, MethodInstanceModel> CallableMethods { get; init; } =
        [];

    // Methods generated code calls rather than IL (an expander's, an import binding's, managed.throw's getters), by
    // canonical name: their arguments come from code no method body shows.
    public ImmutableHashSet<string> GeneratedCallees { get; init; } = [];

    // The methods whose bodies the analysis rewrote on what the whole program does or never does, by canonical name. An edit
    // may change that.
    public ImmutableHashSet<string> ReducedMethods { get; init; } = [];

    public ImmutableDictionary<string, MethodInstanceModel> NativeCallbacks { get; init; } =
        [];

    public ImmutableArray<CliTypeIdentity> DelegateTypes { get; init; } = [];

    // Every type the program allocates, by canonical name: the receivers dispatch and type
    // tests are resolved against.
    public ImmutableArray<CliTypeIdentity> AllocatedTypes { get; init; } = [];

    public ImmutableArray<MethodDefinitionModel> JSImportMethods { get; init; } = [];

    public ImmutableArray<MethodDefinitionModel> WitImportMethods { get; init; } = [];

    public ImmutableArray<HostCallbackDeclaration> HostCallbacks { get; init; } = [];

    public ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>
        JavaScriptAsyncBindings
    { get; init; } = [];

    // CoreLib's conversions, by name, of the values reachable JavaScript boundaries convert.
    public ImmutableDictionary<string, MethodInstanceModel> JavaScriptConversions { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;

    // The program builds a JSException holding a JavaScript error, so its exports offer it back to JavaScript.
    public bool ProducesJavaScriptErrors { get; init; }
}
