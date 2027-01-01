// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Analysis;

// Mutable only during one closure build. The immutable program builder is the
// sole consumer after the work queue has drained.
internal sealed class ReachabilityLedger
{
    internal ImmutableHashSet<EnumMetadataRequirement>.Builder EnumMetadataRequirements { get; } =
        ImmutableHashSet.CreateBuilder<EnumMetadataRequirement>();

    // Every replay writes each reached call site again: a hash table, which the program reads as it is once the build
    // has finished.
    public Dictionary<ManagedCallSiteKey, ManagedCallSite> ManagedCallSites { get; } = [];

    // What each analyzed method adds to the whole program, by canonical name.
    internal Dictionary<string, MethodContribution> Contributions { get; } = new(StringComparer.Ordinal);

    // The items any analyzed method adds, where the compile keeps them (IMethodItemFingerprinter).
    internal HashSet<Metadata.Inputs.InputFingerprint> Items { get; } = [];

    internal Dictionary<EntityKey, ManagedMethodBody> Methods { get; } = [];
    internal Dictionary<string, ManagedMethodBody> ConstructedMethods { get; } = new(StringComparer.Ordinal);
    // The methods of Methods and ConstructedMethods in the order their bodies were added (AddBody), so a reader that
    // has taken in some of them reads only those added since; a body a fold replaced is read from the map.
    internal List<MethodInstanceModel> BodyOrder { get; } = [];

    // Adds a reached method's body: to ConstructedMethods by name or Methods by definition, and to BodyOrder.
    internal void AddBody(MethodInstanceModel method, ManagedMethodBody body)
    {
        if (method.IsConstructed) ConstructedMethods.Add(method.CanonicalName, body);
        else Methods.Add(method.Definition.Key, body);
        BodyOrder.Add(method);
    }

    // The body Methods or ConstructedMethods now holds for a method BodyOrder names.
    internal ManagedMethodBody Body(MethodInstanceModel method) =>
        method.IsConstructed ? ConstructedMethods[method.CanonicalName] : Methods[method.Definition.Key];

    internal Dictionary<string, MethodInstanceModel> MethodInstances { get; } = new(StringComparer.Ordinal);
    // MethodInstances' values in the order they were reached.
    internal List<MethodInstanceModel> MethodInstanceOrder { get; } = [];
    internal HashSet<CliTypeIdentity> ConstructedTypes { get; } = [];
    internal ImmutableHashSet<EntityKey>.Builder RuntimeTypeDefinitions { get; } =
        ImmutableHashSet.CreateBuilder<EntityKey>();
    internal Dictionary<string, FieldInstanceModel> ConstructedFields { get; } = new(StringComparer.Ordinal);
    internal ImmutableDictionary<string, MethodInstanceModel>.Builder MethodDescriptors { get; } =
        ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);
    internal ImmutableDictionary<string, FieldInstanceModel>.Builder FieldDescriptors { get; } =
        ImmutableDictionary.CreateBuilder<string, FieldInstanceModel>(StringComparer.Ordinal);
    internal ImmutableDictionary<string, PropertyInstanceModel>.Builder PropertyDescriptors { get; } =
        ImmutableDictionary.CreateBuilder<string, PropertyInstanceModel>(StringComparer.Ordinal);
    internal ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>.Builder
        ObjectArrayDelegateAdapters
    { get; } = ImmutableDictionary.CreateBuilder<
        string,
        ObjectArrayDelegateAdapterPlan>(StringComparer.Ordinal);
    internal MemberExecutionPlan MemberExecution { get; set; } =
        MemberExecutionPlan.Empty;
    internal ImmutableHashSet<string>.Builder NamedMemberDescriptors { get; } =
        ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
    internal bool RequiresTypeFacts { get; set; }
    internal bool RequiresGenericArguments { get; set; }
    internal bool RequiresDeclaringTypes { get; set; }
    internal bool RequiresGenericDefinitions { get; set; }
    internal bool RequiresAssemblies { get; set; }
    internal bool RequiresElementTypes { get; set; }
    internal bool RequiresNullableUnderlyingTypes { get; set; }
    internal bool RequiresTypeAttributes { get; set; }
    internal bool RequiresInterfaces { get; set; }
    internal bool RequiresMemberNames { get; set; }
    internal bool RequiresManifestResources { get; set; }
    internal bool RequiresAssemblyNames { get; set; }
    internal bool RequiresAssemblyEnumeration { get; set; }
    internal HashSet<EntityKey> Types { get; } = [];
    internal HashSet<EntityKey> Fields { get; } = [];
    internal ImmutableHashSet<string>.Builder Strings { get; } =
        ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
    internal HashSet<EntityKey> StaticInitializers { get; } = [];
    internal ImmutableHashSet<EntityKey>.Builder ModuleInitializers { get; } =
        ImmutableHashSet.CreateBuilder<EntityKey>();
    internal HashSet<string> ConstructedStaticInitializers { get; } = new(StringComparer.Ordinal);
    internal ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Builder Finalizers
    { get; } = ImmutableDictionary.CreateBuilder<CliTypeIdentity, MethodInstanceModel>();
    internal HashSet<ManagedExceptionKind> ImplicitExceptions { get; } = [];
    internal Dictionary<string, ImmutableStack<CompilerDependencyStep>> MethodDependencyPaths { get; } =
        new(StringComparer.Ordinal);
    // Each slot use's dependency path: its first site's.
    internal Dictionary<DispatchSlot, ImmutableStack<CompilerDependencyStep>> DispatchDependencyPaths { get; } = [];
    internal Dictionary<string, ImmutableStack<CompilerDependencyStep>> TypeDependencyPaths { get; } =
        new(StringComparer.Ordinal);
    internal Queue<MethodInstanceModel> Pending { get; } = new();
    internal Queue<(DispatchSlot Slot, DispatchDeclaration Declaration,
        CliTypeIdentity Receiver)> PendingDispatches
    { get; } = new();
    internal HashSet<string> Discovered { get; } = new(StringComparer.Ordinal);
    internal HashSet<string> ConstructedIdentities { get; } = new(StringComparer.Ordinal);
    internal HashSet<CliTypeIdentity> AllocatedTypes { get; } = [];
    internal HashSet<CliTypeIdentity> UninitializedObjectTypes { get; } = [];
    // Every closed type the program has at run time (AddRuntimeType): a Type object can exist only for these and the
    // allocated types.
    internal HashSet<CliTypeIdentity> RuntimeTypes { get; } = [];
    // Of those, the types whose Type object code makes from the type (AddTypeObject).
    internal HashSet<CliTypeIdentity> TypeObjects { get; } = [];

    // Types that only managed optimization kept out of the program (ReachableMethodAnalysis.RequiredTypes).
    internal HashSet<CliTypeIdentity> RequiredTypes { get; } = [];
    // The comparisons with typeof the program makes, and what each holds back (TypeSwitches.TypeSwitchLedger).
    internal TypeSwitches.TypeSwitchLedger TypeSwitches { get; } = new();
    internal Reachability.ReachedExceptions Exceptions { get; } = new();

    // The methods whose rewritten bodies the optimizer ran over again (ReachableMethodAnalysis.OptimizedAgain).
    internal HashSet<string> OptimizedAgain { get; } = new(StringComparer.Ordinal);
    // The methods each body copied in (CilMethodBody.InlinedMethods), by the body's canonical name; a body that copied in
    // none has no entry. The receiver flow's replay reads it (ClosureReceiverFlow.Sources).
    internal Dictionary<string, ImmutableHashSet<string>> InlinedMethods { get; } = new(StringComparer.Ordinal);
    internal HashSet<CliTypeIdentity> StructMarshallingTypes { get; } = [];
    internal bool StructMarshallingFieldNames { get; set; }
    // The parameterless constructors PtrToStructure runs, by the structure type that declares them.
    internal Dictionary<CliTypeIdentity, MethodInstanceModel> StructMarshallingConstructors { get; } = [];
    internal Dictionary<string, DispatchDeclaration> DispatchDeclarations { get; } =
        new(StringComparer.Ordinal);
    // Object's virtual calls whose many-target sites call a shared body, by declaration.
    internal Dictionary<string, MethodInstanceModel> SharedObjectDispatch { get; } =
        new(StringComparer.Ordinal);
    // The shared arrays the program allocates and their GetType, once Array.CreateInstance allocates one.
    internal SharedArrayPlan? SharedArrays { get; set; }
    // Each slot use's targets, by receiver; a site's are those its receiver bound admits.
    internal Dictionary<DispatchSlot, Dictionary<string, DispatchTargetModel>> DispatchTargets { get; } = [];
    internal ImmutableDictionary<string, MethodInstanceModel>.Builder CallableMethods { get; } =
        ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);
    // Methods generated code calls rather than IL: an expander's, an import binding's, managed.throw's getters.
    internal HashSet<string> GeneratedCallees { get; } = new(StringComparer.Ordinal);
    internal ImmutableDictionary<string, MethodInstanceModel>.Builder NativeCallbacks { get; } =
        ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);
    internal ImmutableDictionary<EntityKey, MethodDefinitionModel>.Builder JavaScriptImports { get; } =
        ImmutableDictionary.CreateBuilder<EntityKey, MethodDefinitionModel>();
    internal ImmutableDictionary<EntityKey, MethodDefinitionModel>.Builder WitImports { get; } =
        ImmutableDictionary.CreateBuilder<EntityKey, MethodDefinitionModel>();
    internal ImmutableArray<HostCallbackDeclaration>.Builder HostCallbacks { get; } =
        ImmutableArray.CreateBuilder<HostCallbackDeclaration>();
    internal ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Builder
        JavaScriptAsyncBindings
    { get; } =
        ImmutableDictionary.CreateBuilder<EntityKey, JavaScriptAsyncMethodBinding>();
    internal ImmutableDictionary<string, MethodInstanceModel>.Builder JavaScriptConversions { get; } =
        ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);

    // The program exports a [JSExport] (JavaScriptExportFailureRooter.cs).
    internal bool HasJavaScriptExportBoundary { get; set; }

    // The program builds a JSException holding a JavaScript error (JavaScriptExportFailureRooter.cs).
    internal bool ProducesJavaScriptErrors { get; set; }
}
