// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability;

// One closure's state: what the program reaches so far and the work still queued, with the operations that add to
// them. The closure builder's collaborators apply what they find through it; it lives for one Build, which owns it.
internal sealed class ReachabilitySession : IDisposable
{
    private readonly ReachabilityLedger _state;
    private readonly IDelegateTypeRecognizer _delegateTypes;
    private readonly IFieldRepository _fieldRepository;
    private readonly IFinalizerResolver _finalizerResolver;
    private readonly IReachabilityImportClassifier _importClassifier;
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers;
    private readonly IIntrinsicAddressBodyPlanner _intrinsicAddressBodies;
    private readonly IMethodInstanceResolver _methodInstances;
    private readonly IMethodRepository _methodRepository;
    private readonly IModuleInitializerResolver _moduleInitializers;
    private readonly INullableTypeResolver _nullableTypes;
    private readonly ISymbolFormatter _symbols;
    private readonly ITypeDefinitionResolver _typeDefinitions;
    private readonly ITypeFinder _typeFinder;
    private readonly ITypeIdentityResolver _typeIdentities;
    private readonly ITypeRepository _typeRepository;
    private readonly IGenericCycleSession _genericCycleSession;
    private readonly ITypeInitializerResolver _typeInitializers;
    private readonly IFailedCheckClassifier _failedChecks;
    private readonly IAllocationMethodFinder _allocationMethods;
    private readonly IDispatchCandidateIndex _dispatchCandidateIndex;
    private readonly IReadOnlySet<EntityKey> _outwardBoundaries;
    private readonly MethodDefinitionModel? _entryPoint;
    private readonly ImmutableDictionary<string, CilMethodBody>? _rewrittenBodies;
    // Bodies that replace methods cut at a generic cycle.
    private readonly Dictionary<string, CilMethodBody> _cycleBodies = new(StringComparer.Ordinal);

    // The method instances EnqueueInstance has taken (by reference) and the types AddConstructedType has taken, with
    // whether it kept an element modifier's identity: taking one again changes nothing (the ledger's sets only add, and
    // a dependency path is the first one filed), and finding it here hashes no name, which each repeat used to do
    // several times (about 2.5 s of the #253 SampleApp's closures on the M3). An instance joins only once it passed
    // EnqueueInstance's check, which throws for an open generic each time.
    private readonly HashSet<MethodInstanceModel> _enqueuedInstances = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<(CliTypeIdentity Type, bool RetainsElementModifier)> _constructedTypesTaken = [];

    internal ReachabilitySession(
        ReachabilityLedger state,
        ReachableMethodAnalysisSession methodAnalysis,
        IGenericCycleSession genericCycleSession,
        IDispatchCandidateIndex dispatchCandidateIndex,
        IReadOnlySet<EntityKey> outwardBoundaries,
        MethodDefinitionModel? entryPoint,
        ImmutableDictionary<string, CilMethodBody>? rewrittenBodies,
        IDelegateTypeRecognizer delegateTypes,
        IFieldRepository fieldRepository,
        IFinalizerResolver finalizerResolver,
        IReachabilityImportClassifier importClassifier,
        IMethodInitializationTriggerClassifier initializationTriggers,
        IIntrinsicAddressBodyPlanner intrinsicAddressBodies,
        IMethodInstanceResolver methodInstances,
        IMethodRepository methodRepository,
        IModuleInitializerResolver moduleInitializers,
        INullableTypeResolver nullableTypes,
        ISymbolFormatter symbols,
        ITypeDefinitionResolver typeDefinitions,
        ITypeFinder typeFinder,
        ITypeIdentityResolver typeIdentities,
        ITypeRepository typeRepository,
        ITypeInitializerResolver typeInitializers,
        IFailedCheckClassifier failedChecks,
        IAllocationMethodFinder allocationMethods)
    {
        _allocationMethods = allocationMethods ?? throw new ArgumentNullException(nameof(allocationMethods));
        _failedChecks = failedChecks ?? throw new ArgumentNullException(nameof(failedChecks));
        _typeInitializers = typeInitializers;
        _state = state;
        MethodAnalysis = methodAnalysis;
        _genericCycleSession = genericCycleSession;
        _dispatchCandidateIndex = dispatchCandidateIndex;
        _outwardBoundaries = outwardBoundaries;
        _entryPoint = entryPoint;
        _rewrittenBodies = rewrittenBodies;
        _delegateTypes = delegateTypes;
        _fieldRepository = fieldRepository;
        _finalizerResolver = finalizerResolver;
        _importClassifier = importClassifier;
        _initializationTriggers = initializationTriggers;
        _intrinsicAddressBodies = intrinsicAddressBodies;
        _methodInstances = methodInstances;
        _methodRepository = methodRepository;
        _moduleInitializers = moduleInitializers;
        _nullableTypes = nullableTypes;
        _symbols = symbols;
        _typeDefinitions = typeDefinitions;
        _typeFinder = typeFinder;
        _typeIdentities = typeIdentities;
        _typeRepository = typeRepository;
    }

    internal ReachabilityLedger State => _state;

    // The type facts the program reads so far.
    internal RuntimeTypeFactReads TypeFactReads => new(
        _state.RequiresGenericArguments,
        _state.RequiresDeclaringTypes,
        _state.RequiresGenericDefinitions,
        _state.RequiresElementTypes,
        _state.RequiresInterfaces,
        _state.RequiresNullableUnderlyingTypes);

    // The type facts closure planned so far for the reads the program has, which each derived root expansion grows by
    // the types the closure has gained since.
    internal RuntimeTypeFactsClosure? TypeFactsClosure { get; set; }

    // The structs whose default comparison and hash code the program reaches so far.
    internal HashSet<(CliTypeIdentity Type, StructComparison Comparison)> StructComparisons { get; } = [];

    // The intrinsic type roots planned so far.
    internal RuntimeIntrinsicTypeRoots? IntrinsicTypeRoots { get; set; }

    // How many of the methods reached, in the order reached, the object array delegate adapters are planned for.
    internal int AdapterMethodsRead { get; set; }

    // The methods reached that ask for member execution, and how many of the methods reached, in the order reached,
    // have been read for them.
    internal List<MethodInstanceModel> MemberExecutionDemands { get; } = [];
    internal int MemberExecutionMethodsRead { get; set; }

    // Types whose handles method bodies name; RuntimeHelpers.RunClassConstructor compiles their initializers.
    internal HashSet<CliTypeIdentity> TypeHandleSeeds { get; } = [];

    // The dependency path of the code being applied, recorded for what it reaches.
    internal ImmutableStack<CompilerDependencyStep> CurrentDependencyPath { get; set; } =
        ImmutableStack<CompilerDependencyStep>.Empty;

    // The receiver whose dispatch is being resolved: the method that created the receiver led to its targets as much
    // as the call site did.
    internal CliTypeIdentity? CurrentReceiver { get; set; }

    internal Queue<ReachableMethodRequest> IntrinsicAddressBodies { get; } = new();

    // Methods are classified and their analysis started when they are discovered; the closure still applies them,
    // and any classification failure, in discovery order.
    internal ReachableMethodAnalysisSession MethodAnalysis { get; }

    internal Dictionary<string, DiscoveredMethod> DiscoveredRequests { get; } = new(StringComparer.Ordinal);

    public void Dispose() => MethodAnalysis.Dispose();

    internal void Enqueue(MethodDefinitionModel method)
    {
        EnqueueInstance(DirectInstance(method));
    }

    internal void VisitInvokedRoot(MethodDefinitionModel method, string role)
    {
        RejectOpenRoot(method, role);
        VisitMethod(CilOperation.Call, DirectInstance(method));
    }

    internal (
        int TypeCount,
        int RuntimeTypeDefinitionCount,
        int ConstructedTypeCount,
        int AllocatedTypeCount,
        int MethodInstanceCount,
        int MethodDescriptorCount,
        int FieldDescriptorCount,
        int PropertyDescriptorCount,
        int ObjectArrayDelegateAdapterCount,
        int MemberExecutionMethodCount,
        int MemberExecutionFieldCount,
        int MemberExecutionDispatchTargetCount,
        int DynamicInvokeMethodCount,
        bool HasMemberExecutionDemand,
        bool HasDynamicInvokeDemand,
        bool RequiresTypeFacts,
        bool RequiresGenericArguments,
        bool RequiresDeclaringTypes,
        bool RequiresGenericDefinitions,
        bool RequiresAssemblies,
        bool RequiresElementTypes,
        bool RequiresTypeAttributes,
        bool RequiresInterfaces,
        bool RequiresMemberNames,
        bool RequiresManifestResources,
        bool RequiresAssemblyNames,
        bool RequiresAssemblyEnumeration,
        bool RequiresNullableUnderlyingTypes)
        CaptureClosureStamp() => (
        _state.Types.Count,
        _state.RuntimeTypeDefinitions.Count,
        _state.ConstructedTypes.Count,
        _state.AllocatedTypes.Count,
        _state.MethodInstances.Count,
        _state.MethodDescriptors.Count,
        _state.FieldDescriptors.Count,
        _state.PropertyDescriptors.Count,
        _state.ObjectArrayDelegateAdapters.Count,
        _state.MemberExecution.Methods.Count,
        _state.MemberExecution.Fields.Count,
        _state.MemberExecution.Methods.Values.Sum(
            execution => execution.Targets.Length),
        _state.MemberExecution.DelegateInvocation?.Methods.Count ?? 0,
        _state.MemberExecution.UnsupportedTarget is not null,
        _state.MemberExecution.DelegateInvocation is not null,
        _state.RequiresTypeFacts,
        _state.RequiresGenericArguments,
        _state.RequiresDeclaringTypes,
        _state.RequiresGenericDefinitions,
        _state.RequiresAssemblies,
        _state.RequiresElementTypes,
        _state.RequiresTypeAttributes,
        _state.RequiresInterfaces,
        _state.RequiresMemberNames,
        _state.RequiresManifestResources,
        _state.RequiresAssemblyNames,
        _state.RequiresAssemblyEnumeration,
        _state.RequiresNullableUnderlyingTypes);

    private void EnsureModuleInitialized(AssemblyIdentity assembly)
    {
        if (!_moduleInitializers.TryResolve(assembly, out var initializer) ||
            !_state.ModuleInitializers.Add(initializer.Key))
        {
            return;
        }

        _state.StaticInitializers.Add(initializer.Key);
        Enqueue(initializer);
    }

    internal void AddCallable(MethodInstanceModel method)
    {
        if (_state.CallableMethods.TryAdd(method.CanonicalName, method) &&
            _intrinsicAddressBodies.Plan(method) is { } request)
        {
            IntrinsicAddressBodies.Enqueue(request);
            MethodAnalysis.Prefetcher.Prefetch(request);
        }
    }

    // A method generated code calls: reached as any other, and recorded as called from no method body.
    internal void EnqueueGenerated(MethodInstanceModel method)
    {
        _state.GeneratedCallees.Add(method.CanonicalName);
        EnqueueInstance(method);
    }

    internal void VisitGenerated(CilOperation operation, MethodInstanceModel method)
    {
        _state.GeneratedCallees.Add(method.CanonicalName);
        VisitMethod(operation, method);
    }

    internal void EnqueueInstance(MethodInstanceModel method)
    {
        if (_enqueuedInstances.Contains(method)) return;
        EnsureModuleInitialized(method.Definition.Key.Assembly);
        if (method.Definition.GenericArity != method.MethodArguments.Length ||
            method.DeclaringType.ContainsGenericParameters ||
            method.MethodArguments.Any(argument => argument.ContainsGenericParameters) ||
            method.Signature.ReturnSignatureType.ContainsGenericParameters ||
            method.Signature.ParameterSignatureTypes.Any(
                parameter => parameter.ContainsGenericParameters))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                $"reachable method '{method.CanonicalName}' contains an unresolved " +
                "generic parameter and requires a closed AOT specialization"));
        }
        _enqueuedInstances.Add(method);
        if (method.IsConstructed)
        {
            AddConstructedIdentity(method.CanonicalName);
        }
        if (_state.Discovered.Add(method.CanonicalName))
        {
            var cut = _genericCycleSession.Admit(method, GenericCycleParents());
            if (cut is not null)
            {
                _cycleBodies.Add(method.CanonicalName, cut);
            }
            _state.MethodDependencyPaths.Add(method.CanonicalName, CurrentDependencyPath);
            _state.Pending.Enqueue(method);
            DiscoveredRequests[method.CanonicalName] = Discover(method);
        }
    }

    // The methods that led to the one being discovered: the method whose code is being applied and, for a dispatch
    // target, the method that first named the receiver's type.
    private IEnumerable<string> GenericCycleParents()
    {
        if (NearestMethod(CurrentDependencyPath) is { } caller)
        {
            yield return caller;
        }
        if (CurrentReceiver is not null &&
            _state.TypeDependencyPaths.TryGetValue(CurrentReceiver.CanonicalName, out var receiverPath) &&
            NearestMethod(receiverPath) is { } creator)
        {
            yield return creator;
        }

        static string? NearestMethod(ImmutableStack<CompilerDependencyStep> path)
        {
            foreach (var step in path)
            {
                if (step.Kind == CompilerDependencyKind.MethodDependency &&
                    step.Source.InstanceIdentity is { } identity)
                {
                    return identity;
                }
            }
            return null;
        }
    }

    // Classifies a discovered method and, unless an import handles it, starts its analysis.
    // Classification reads only the method, its dependency path (recorded as it is queued)
    // and the closure's fixed boundaries.
    private DiscoveredMethod Discover(MethodInstanceModel method)
    {
        ReachabilityImportAnalysis import;
        try
        {
            // A known-argument copy is reached only by the direct calls that pass its values, never from outside: it
            // is no boundary nor the entry point, though it shares their key.
            var copy = method.IsCopy;
            import = _importClassifier.Classify(new ReachabilityImportRequest(
                method,
                !copy && _outwardBoundaries.Contains(method.Definition.Key),
                !copy && _entryPoint?.Key == method.Definition.Key)
            {
                DependencyPath = _state.MethodDependencyPaths[method.CanonicalName],
            });
        }
        catch (Exception exception)
        {
            return new(null, ExceptionDispatchInfo.Capture(exception), null);
        }
        if (import.IsHandled)
        {
            return new(import, null, null);
        }
        var request = new ReachableMethodRequest(method)
        {
            DependencyPath = _state.MethodDependencyPaths[method.CanonicalName],
            RewrittenBody = _cycleBodies.GetValueOrDefault(method.CanonicalName) ??
                _rewrittenBodies?.GetValueOrDefault(method.CanonicalName),
        };
        MethodAnalysis.Prefetcher.Prefetch(request);
        return new(import, null, request);
    }

    internal void AddAllocatedType(CliTypeIdentity type)
    {
        if (!_state.AllocatedTypes.Add(type))
        {
            return;
        }

        SeeTypeObject(type);
        if (_allocationMethods.Find(type) is { } allocation) EnqueueGenerated(allocation);

        EnqueueDispatches(_dispatchCandidateIndex.Index(
            new DispatchReceiverCandidate(type)));
    }

    internal void AddDispatch(string key, DispatchDeclaration declaration)
    {
        var candidates = _dispatchCandidateIndex.Index(
            new DispatchDeclarationCandidate(key, declaration));
        if (!_state.DispatchDeclarations.TryAdd(key, declaration))
        {
            return;
        }

        _state.DispatchDependencyPaths.TryAdd(
            new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName), CurrentDependencyPath);
        EnqueueDispatches(candidates);
    }

    // A dispatched slot use's candidates wait for the receiver flow when the closure dispatches by it. The analyzer sets
    // it right after making the session (the flow is made from the session's state), before anything is dispatched.
    internal ReceiverFlow.ReceiverFlowDispatchGate DispatchGate { get; set; } = null!;

    private void EnqueueDispatches(ImmutableArray<DispatchCandidate> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (DispatchGate.Holds(candidate)) continue;
            _state.PendingDispatches.Enqueue((
                candidate.Slot,
                candidate.Declaration,
                candidate.Receiver));
        }
    }

    internal void AddConstructedType(
        CliTypeIdentity type,
        bool retainElementModifierIdentity = false)
    {
        if (!_constructedTypesTaken.Add((type, retainElementModifierIdentity))) return;
        _state.TypeDependencyPaths.TryAdd(type.CanonicalName, CurrentDependencyPath);
        var isElementModifier = type.Shape is
            CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer;
        // A function pointer type, an array's element as a pointer type is, keeps its identity the same way; it has no
        // element of its own.
        if (type.Shape is CliTypeShape.GenericInstantiation or
                CliTypeShape.SzArray or CliTypeShape.Array ||
            (isElementModifier || type.Shape == CliTypeShape.FunctionPointer) && retainElementModifierIdentity)
        {
            AddConstructedIdentity(type.CanonicalName);
            if (_state.ConstructedTypes.Add(type) && type.Shape is CliTypeShape.SzArray or CliTypeShape.Array)
                _state.TypeSwitches.See(type.ElementType!);
        }
        if (isElementModifier)
        {
            AddConstructedType(type.ElementType!);
        }
        foreach (var argument in type.TypeArguments)
        {
            AddConstructedType(argument);
        }
    }

    // Types only a removed allocation named: a failure in one still says which code led there.
    internal void AddRequiredTypes(ImmutableArray<CliTypeIdentity> types)
    {
        foreach (var type in types)
        {
            _state.TypeDependencyPaths.TryAdd(type.CanonicalName, CurrentDependencyPath);
            _state.RequiredTypes.Add(type);
        }
    }

    private void AddConstructedIdentity(string identity)
    {
        _state.ConstructedIdentities.Add(identity);
    }

    // A run-time type whose Type object the program can make.
    internal void AddTypeObject(CliTypeIdentity type)
    {
        AddRuntimeType(type);
        if (_state.TypeObjects.Add(type)) SeeTypeObject(type);
    }

    // A closed type the program needs at run time: its type id, and what its definition adds.
    internal void AddRuntimeType(CliTypeIdentity type)
    {
        _state.TypeDependencyPaths.TryAdd(type.CanonicalName, CurrentDependencyPath);
        _state.RuntimeTypes.Add(type);
        if (type.Shape is CliTypeShape.Named or
            CliTypeShape.GenericInstantiation)
        {
            try
            {
                var definition = _typeDefinitions.ResolveTypeIdentity(type);
                _state.Types.Add(definition.Key);
                if (type.Shape == CliTypeShape.Named && definition.GenericArity > 0)
                {
                    _state.RuntimeTypeDefinitions.Add(definition.Key);
                }
            }
            catch (CompilerException exception)
            {
                throw new CompilerException(exception.Diagnostic with
                {
                    Message = $"runtime type '{type.CanonicalName}' could not be resolved: " +
                        exception.Diagnostic.Message,
                }, exception);
            }
            return;
        }
        if (PrimitiveTypeNames.TryGetFullName(type.CanonicalName, out var primitive))
        {
            _state.Types.Add(_typeFinder.FindType(primitive, "a primitive type's Type object").Key);
        }
    }

    // A type whose Type object the program can make, and an array type's element, whose Type object the array's element
    // type id makes (TypeSwitches.TypeSwitchLedger).
    private void SeeTypeObject(CliTypeIdentity type)
    {
        _state.TypeSwitches.See(type);
        if (type.Shape is CliTypeShape.SzArray or CliTypeShape.Array) _state.TypeSwitches.See(type.ElementType!);
    }

    internal void VisitEntity(CilOperation operation, EntityKey key)
    {
        if (operation == CilOperation.NewArray)
        {
            _state.Types.Add(key);
            _state.Types.Add(_typeFinder.FindType("System.Array", "an array").Key);
            return;
        }
        if (operation is CilOperation.CastClass or CilOperation.IsInstance)
        {
            _state.Types.Add(key);
            AddConstructedType(_typeIdentities.GetTypeIdentity(key));
            return;
        }
        if (operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)
        {
            var target = _methodRepository.GetMethod(key);
            VisitMethod(operation, DirectInstance(target));
            return;
        }
        if (operation is CilOperation.LoadField or CilOperation.LoadFieldAddress or
            CilOperation.StoreField or CilOperation.LoadStaticField or
            CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
        {
            var field = _fieldRepository.GetField(key);
            VisitField(new FieldInstanceModel(
                field,
                _typeIdentities.GetTypeIdentity(field.DeclaringType),
                field.SignatureType));
        }
    }

    internal bool IsDelegateInvoke(MethodInstanceModel method) =>
        method.Definition.Name == "Invoke" && _delegateTypes.Recognize(method.DeclaringType);

    internal void VisitMethod(CilOperation operation, MethodInstanceModel target)
    {
        EnqueueInstance(target);
        EnsureInitializedForCall(target);
        _state.Types.Add(target.Definition.DeclaringType);
        AddConstructedType(target.DeclaringType);
        foreach (var argument in target.MethodArguments)
        {
            AddConstructedType(argument);
        }
        // Closed method signatures can introduce constructed return and
        // parameter types without an explicit type operand in the CIL
        // body (for example, TEnum[] from Enum.GetValues<TEnum>()). Keep
        // their layouts available to intrinsic emitters and array casts.
        AddConstructedType(target.Signature.ReturnSignatureType);
        foreach (var parameter in target.Signature.ParameterSignatureTypes)
        {
            AddConstructedType(parameter);
        }
        // A Type.GetProperty a reducer answers later (RuntimeTypeMethodLookupReducer) returns a property descriptor, whose
        // accessors are method descriptors; the program constructs their classes now, so a call on the result is not
        // taken to have no receiver before the answer exists.
        if (MethodLookups.MethodLookupApis.Describe(target) is { Kind: MemberLookupKind.Property })
        {
            AddDescriptorImplementationType(Layout.MemberDescriptorTypes.Property);
            AddDescriptorImplementationType(Layout.MemberDescriptorTypes.Method);
        }
        if (operation == CilOperation.NewObject) AddFinalizer(target.DeclaringType);
    }

    // The runtime calls the finalizer of the objects of a type that has one.
    internal void AddFinalizer(CliTypeIdentity type)
    {
        if (_finalizerResolver.Resolve(type) is not { } finalizer) return;
        _state.Finalizers[type] = finalizer;
        EnqueueInstance(finalizer);
    }

    internal void VisitField(FieldInstanceModel field)
    {
        if (field.IsConstructed)
        {
            _state.ConstructedFields.TryAdd(field.CanonicalName, field);
        }
        _state.Fields.Add(field.Definition.Key);
        _state.Types.Add(field.Definition.DeclaringType);
        AddConstructedType(field.DeclaringType);
        AddConstructedType(field.FieldType);
        if (!field.Definition.IsStatic)
        {
            return;
        }

        EnsureModuleInitialized(field.Definition.Key.Assembly);
        EnsureTypeInitialized(field.Definition.DeclaringType, field.DeclaringType);
    }

    internal void AddMethodDescriptor(MethodInstanceModel method)
    {
        if (!_state.MethodDescriptors.TryAdd(method.CanonicalName, method))
        {
            return;
        }

        AddDescriptorImplementationType(Layout.MemberDescriptorTypes.Of(method.Definition));
        AddDescriptorType(method.DeclaringType);
        AddDescriptorType(method.Signature.ReturnSignatureType);
        foreach (var parameter in method.Signature.ParameterSignatureTypes)
        {
            AddDescriptorType(parameter);
        }
        foreach (var argument in method.MethodArguments)
        {
            AddDescriptorType(argument);
        }
    }

    internal void AddFieldDescriptor(FieldInstanceModel field)
    {
        if (!_state.FieldDescriptors.TryAdd(field.CanonicalName, field))
        {
            return;
        }

        AddDescriptorImplementationType(Layout.MemberDescriptorTypes.Field);
        AddDescriptorType(field.DeclaringType);
        AddDescriptorType(field.FieldType);
    }

    internal void AddPropertyDescriptor(PropertyInstanceModel property)
    {
        if (_state.PropertyDescriptors.TryGetValue(
                property.CanonicalName,
                out var existing))
        {
            if (!existing.HasEquivalentDescriptorFacts(property))
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.RuntimeContract,
                    $"member descriptor '{property.CanonicalName}' has contradictory properties"));
            }
            return;
        }
        _state.PropertyDescriptors.Add(property.CanonicalName, property);

        AddDescriptorImplementationType(Layout.MemberDescriptorTypes.Property);
        AddDescriptorType(property.DeclaringType);
        AddDescriptorType(property.PropertyType);
        foreach (var parameter in property.IndexParameterTypes)
        {
            AddDescriptorType(parameter);
        }
    }

    private void AddDescriptorImplementationType(string fullName)
    {
        var definition = _typeFinder.FindType(fullName, "a reflected member");
        _state.Types.Add(definition.Key);
        AddAllocatedType(_typeIdentities.GetTypeIdentity(definition.Key));
    }

    internal void AddDescriptorType(CliTypeIdentity type)
    {
        AddTypeObject(type);
        AddConstructedType(type, retainElementModifierIdentity: true);
    }

    internal void AddMemberExecutionValue(CliTypeIdentity type)
    {
        if (type.StackKind is not (CliValueKind.ManagedReference or CliValueKind.Void))
        {
            AddAllocatedType(_nullableTypes.Resolve(type) ?? type);
        }
    }

    // PtrToStructure runs a structure's parameterless constructor, of any accessibility, when it creates the
    // structure by its runtime type; a type without one, or a generic one, which cannot be marshalled, has none.
    internal void AddStructureConstructor(CliTypeIdentity type)
    {
        if (type.Shape != CliTypeShape.Named || _state.StructMarshallingConstructors.ContainsKey(type))
        {
            return;
        }
        var constructor = _typeDefinitions.ResolveTypeIdentity(type)
            .Methods
            .Select(_methodRepository.GetMethod)
            .SingleOrDefault(candidate =>
                candidate.Name == ".ctor" && !candidate.IsStatic && candidate.Signature.ParameterTypes.IsEmpty);
        if (constructor is null)
        {
            return;
        }
        var instance = DirectInstance(constructor);
        _state.StructMarshallingConstructors.Add(type, instance);
        EnqueueInstance(instance);
    }

    internal void EnsureInitializedForCall(MethodInstanceModel target)
    {
        if (_initializationTriggers.Classify(target.Definition))
            EnsureTypeInitialized(target.Definition.DeclaringType, target.DeclaringType);
    }

    internal void EnsureTypeInitialized(EntityKey definition, CliTypeIdentity declaringType)
    {
        var typeDefinition = _typeRepository.GetTypeDefinition(definition);
        // Only a generic type's instantiations are initialized; RunClassConstructor of the definition itself
        // (typeof(List<>).TypeHandle) does nothing, as on desktop .NET.
        if (typeDefinition.GenericArity > 0 && declaringType.Shape != CliTypeShape.GenericInstantiation)
        {
            return;
        }
        // An initializer that only stores default values into its own type's statics changes nothing, so the type
        // needs neither it nor a check that it ran.
        if (_typeInitializers.Resolve(typeDefinition) is not { } initializer)
        {
            return;
        }
        if (declaringType.Shape == CliTypeShape.GenericInstantiation)
        {
            var constructedInitializer = ConstructedInstance(
                initializer,
                declaringType.TypeArguments);
            _state.ConstructedStaticInitializers.Add(constructedInitializer.CanonicalName);
            EnqueueInstance(constructedInitializer);
        }
        else
        {
            _state.StaticInitializers.Add(initializer.Key);
            Enqueue(initializer);
        }
    }

    internal MethodInstanceModel DirectInstance(MethodDefinitionModel method) =>
        _methodInstances.ResolveMethodInstance(
            method.Key.Assembly,
            method.Key.MetadataToken,
            _symbols.Format(method),
            0);

    private MethodInstanceModel ConstructedInstance(
        MethodDefinitionModel method,
        ImmutableArray<CliTypeIdentity> typeArguments) =>
        _methodInstances.ResolveMethodInstance(
            method.Key.Assembly,
            method.Key.MetadataToken,
            _symbols.Format(method),
            0,
            new CliGenericContext(typeArguments, []));

    // managed.throw calls the kind's CoreLib getter for a failed check's
    // exception, or for the report of a stop, which allocates no exception. A program whose failed checks trap calls none.
    internal void AddImplicit(ManagedExceptionKind kind, string? typeName)
    {
        if (_failedChecks.Throws(kind) && _state.ImplicitExceptions.Add(kind))
        {
            if (typeName is not null)
            {
                var type = _typeFinder.FindType(typeName, RuntimeExceptionGetters.Feature(kind));
                _state.Types.Add(type.Key);
                AddAllocatedType(_typeIdentities.GetTypeIdentity(type.Key));
            }
            var getter = RuntimeExceptionGetters.MethodName(kind);
            EnqueueGenerated(DirectInstance(_typeFinder.FindType(RuntimeExceptionGetters.TypeName, RuntimeExceptionGetters.Feature(kind)).Methods
                .Select(_methodRepository.GetMethod)
                .ContractMember(method => method.Name == getter, RuntimeExceptionGetters.TypeName, getter,
                    $"for implicit {kind} checks")));
        }
    }

    internal void RejectOpenRoot(MethodDefinitionModel method, string role)
    {
        var declaringType = _typeRepository.GetTypeDefinition(method.DeclaringType);
        if (method.GenericArity == 0 && declaringType.GenericArity == 0)
        {
            return;
        }
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.UnsupportedMetadata,
            $"open generic {role} '{_symbols.Format(method)}' " +
            "requires a closed AOT specialization"));
    }

    internal sealed record DiscoveredMethod(
        ReachabilityImportAnalysis? Import,
        ExceptionDispatchInfo? Failure,
        ReachableMethodRequest? Request);
}
