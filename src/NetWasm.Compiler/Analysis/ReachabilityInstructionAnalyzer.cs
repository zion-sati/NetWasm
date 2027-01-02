// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReachabilityInstructionAnalyzer(
    ITypeFinder typeFinder,
    ITypeIdentityResolver typeIdentities,
    ICalledMethodResolver calledMethods,
    ITypeOperandResolver typeOperands,
    IDispatchSiteKeyBuilder dispatchSiteKeys,
    IDelegateMethodClassifier delegateMethods,
    INullableTypeResolver nullableTypes,
    IManagedCallSiteFactory managedCallSites,
    INativeCallbackDeclarationValidator nativeCallbacks,
    IDispatchReceiverBoundResolver receiverBounds,
    IRuntimeIntrinsicRegistry intrinsics,
    IOperandTypeObjectClassifier typeObjects,
    TypeSwitches.IConstructedTypeLookupReader constructedTypeLookups) : IReachabilityInstructionAnalyzer
{
    private readonly TypeSwitches.IConstructedTypeLookupReader _constructedTypeLookups = constructedTypeLookups ??
        throw new ArgumentNullException(nameof(constructedTypeLookups));

    private readonly IOperandTypeObjectClassifier _typeObjects = typeObjects ??
        throw new ArgumentNullException(nameof(typeObjects));

    public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var groups = new Facts[Math.Max(1, request.GroupCount + 1)];
        for (var group = 0; group < groups.Length; group++) groups[group] = new Facts();
        var instructions = request.Body.Instructions;
        for (var instructionIndex = 0; instructionIndex < instructions.Length; instructionIndex++)
        {
            var instruction = instructions[instructionIndex];
            var facts = groups[request.Groups.IsDefaultOrEmpty ? 0 : request.Groups[instructionIndex]];
            if (instruction.Operation == CilOperation.Constrained &&
                instruction.Operand is not CilOperand.TypeIdentity)
            {
                throw new InvalidOperationException(
                    "A constrained instruction requires a type identity operand.");
            }

            var calledMethod = calledMethods.Resolve(instruction);
            if (calledMethod is not null)
            {
                facts.RequiresMemberNames |= ReachabilityMarkers.RequiresMemberNames(calledMethod);
                facts.RequiresGenericArguments |= ReachabilityMarkers.RequiresGenericArguments(calledMethod);
                facts.RequiresDeclaringTypes |= ReachabilityMarkers.RequiresDeclaringTypes(calledMethod);
                facts.RequiresGenericDefinitions |= ReachabilityMarkers.RequiresGenericDefinitions(calledMethod);
                facts.RequiresAssemblies |= ReachabilityMarkers.RequiresAssemblies(calledMethod);
                facts.RequiresElementTypes |= ReachabilityMarkers.RequiresElementTypes(calledMethod);
                facts.RequiresNullableUnderlyingTypes |= ReachabilityMarkers.RequiresNullableUnderlyingTypes(calledMethod);
                facts.RequiresTypeAttributes |= ReachabilityMarkers.RequiresTypeAttributes(calledMethod);
                facts.RequiresInterfaces |= ReachabilityMarkers.RequiresInterfaces(calledMethod);
                facts.RequiresManifestResources |= ReachabilityMarkers.RequiresManifestResources(calledMethod);
                facts.RequiresAssemblyNames |= ReachabilityMarkers.RequiresAssemblyNames(calledMethod);
                facts.RequiresAssemblyEnumeration |= ReachabilityMarkers.RequiresAssemblyEnumeration(calledMethod);
                if (ReachabilityMarkers.FindsConstructedType(calledMethod))
                {
                    if (_constructedTypeLookups.Read(request.Body, instructionIndex) is { } definition)
                        facts.LookedUpDefinitions.Add(definition);
                    else
                        facts.LooksUpUnknownDefinition = true;
                }
                facts.CallSites.Add(managedCallSites.Create(
                    request.Method,
                    request.Body,
                    instructionIndex,
                    calledMethod,
                    typeOperands)
                    );
            }
            // A retrieval of attributes on a Type known only at run time is answered after the closure, by a switch
            // that builds an array of its filter (RuntimeTypeAttributeQueryReducer): the array type is constructed
            // now, so what the calls on the query's result reach (a foreach's GetEnumerator, the enumerator's
            // MoveNext and Current) is in the closure the receiver flow settles, not only in a later round's.
            if (calledMethod is { Definition.Name: "GetCustomAttributes" } && AttributeQueryApis.IsQuery(calledMethod) &&
                RetrievalFilter(calledMethod, instructions, instructionIndex) is { } filter)
            {
                // An open generic filter's matches are of different constructed types: Attribute[]. A named type has
                // a full name and no type arguments (an instantiation is a generic instantiation's).
                var element = filter.Shape == CliTypeShape.Named && filter.FullName!.Contains('`', StringComparison.Ordinal)
                        ? typeIdentities.GetTypeIdentity(typeFinder.FindType("System.Attribute", "a query of a type's attributes").Key)
                        : filter;
                var answer = CliTypeIdentity.SzArray(element);
                facts.RuntimeTypes.Add(element);
                facts.AllocatedTypes.Add(answer);
                facts.ConstructedTypes.Add(answer);
            }
            if (instruction.Operation == CilOperation.NewObject && calledMethod is not null)
            {
                if (!calledMethod.DeclaringType.IsValueType)
                {
                    facts.AllocatedTypes.Add(calledMethod.DeclaringType);
                }

                if (delegateMethods.Classify(calledMethod) == DelegateMethodKind.Constructor)
                {
                    facts.Types.Add(calledMethod.Definition.DeclaringType);
                    facts.ConstructedTypes.Add(calledMethod.DeclaringType);
                    continue;
                }
            }
            if (instruction.Operation == CilOperation.Box &&
                instruction.Operand is CilOperand.TypeIdentity boxedType)
            {
                var nullableUnderlyingType = nullableTypes.Resolve(boxedType.Value);
                if (nullableUnderlyingType is not null)
                {
                    facts.RuntimeTypes.Add(nullableUnderlyingType);
                }
                facts.AllocatedTypes.Add(nullableUnderlyingType ?? boxedType.Value);
            }
            if (instruction.Operation == CilOperation.NewArray)
            {
                var elementType = typeOperands.Resolve(instruction, request.Method);
                var arrayType = CliTypeIdentity.SzArray(elementType);
                facts.RuntimeTypes.Add(elementType);
                facts.AllocatedTypes.Add(arrayType);
                facts.ConstructedTypes.Add(arrayType);
            }
            if (instruction.Operation is CilOperation.NewRectangularArray or
                CilOperation.NewBoundedRectangularArray)
            {
                var arrayType = typeOperands.Resolve(instruction, request.Method);
                facts.RuntimeTypes.Add(arrayType.ElementType!);
                facts.AllocatedTypes.Add(arrayType);
                facts.ConstructedTypes.Add(arrayType);
            }
            if (instruction.Operation is CilOperation.MaterializeType or CilOperation.GetObjectType)
            {
                var typeFacade = typeFinder.FindType(RuntimeTypeObjects.ClassName, "typeof or GetType");
                facts.Types.Add(typeFacade.Key);
                facts.AllocatedTypes.Add(typeIdentities.GetTypeIdentity(typeFacade.Key));
                if (instruction.Operation == CilOperation.GetObjectType &&
                    instruction.Operand is CilOperand.TypeIdentity constrainedType)
                {
                    facts.RuntimeTypes.Add(constrainedType.Value);
                    facts.TypeObjects.Add(constrainedType.Value);
                }
                // An optimization found out which class the object is of. The program doesn't name the class there, so it is no
                // named type (RuntimeTypes): what named types bring into a program would then grow with what is optimized.
                if (CilTypeMaterialization.IsExactObjectType(instruction))
                {
                    var exactType = typeOperands.Resolve(instruction, request.Method);
                    facts.TypeObjects.Add(exactType);
                    facts.ConstructedTypes.Add(exactType);
                }
            }
            if (instruction.Operation == CilOperation.GetTypeFacts)
            {
                facts.RequiresTypeFacts = true;
            }
            if (instruction.Operation == CilOperation.LoadTypeToken)
            {
                var runtimeType = typeOperands.Resolve(instruction, request.Method);
                facts.RuntimeTypes.Add(runtimeType);
                facts.TypeObjects.Add(runtimeType);
                facts.ConstructedTypes.Add(runtimeType);
                continue;
            }
            if (instruction.Operation == CilOperation.LoadMethodToken)
            {
                var descriptor = instruction.Operand is CilOperand.MethodInstance method
                    ? method.Value
                    : throw new InvalidOperationException(
                        "A method-token instruction requires a method instance operand.");
                facts.MethodDescriptors.Add(descriptor);
                continue;
            }
            if (instruction.Operation == CilOperation.LoadFieldToken)
            {
                var descriptor = instruction.Operand switch
                {
                    CilOperand.FieldInstance field => field.Value,
                    _ => throw new InvalidOperationException(
                        "A field-token instruction requires a field operand."),
                };
                facts.FieldDescriptors.Add(descriptor);
                continue;
            }
            if (instruction.Operation == CilOperation.InitializeArrayData)
            {
                // The initializer's bytes are copied from the field's static data.
                facts.Fields.Add(((CilOperand.ArrayInitializerData)instruction.Operand).Field);
                continue;
            }
            if (instruction.Operation == CilOperation.CreateReadOnlySpanFromRva)
            {
                var span = instruction.Operand as CilOperand.ReadOnlySpanData ??
                    throw new InvalidOperationException(
                        "An RVA span instruction requires span data metadata.");
                facts.Fields.Add(span.Field);
                facts.ConstructedTypes.Add(span.SpanType);
                facts.ConstructedTypes.Add(span.ElementType);
                continue;
            }
            if (instruction.Operation == CilOperation.LoadStaticDataElement)
            {
                var data = instruction.Operand as CilOperand.ReadOnlySpanData ??
                    throw new InvalidOperationException(
                        "A static data element instruction requires span data metadata.");
                facts.Fields.Add(data.Field);
                facts.ConstructedTypes.Add(data.ElementType);
                continue;
            }
            // A delegate's Invoke is the runtime's: its type's invoke helper, which a call, direct or
            // virtual, runs and which its address names. A virtual address load keeps its dispatch
            // site, whose target is the same helper.
            if (calledMethod is not null &&
                instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.LoadFunction &&
                delegateMethods.Classify(calledMethod) == DelegateMethodKind.Invoke)
            {
                facts.Types.Add(calledMethod.Definition.DeclaringType);
                if (instruction.Operation == CilOperation.LoadFunction)
                {
                    facts.CallableMethods.Add(calledMethod);
                }
                continue;
            }
            if (instruction.Operation == CilOperation.LoadFunction && calledMethod is not null)
            {
                if (calledMethod.Definition.NativeCallback is not null)
                {
                    nativeCallbacks.ValidateAddressTarget(calledMethod);
                    facts.NativeCallbacks.Add(calledMethod);
                    facts.Methods.Add(new(CilOperation.Call, calledMethod));
                    continue;
                }
                facts.CallableMethods.Add(calledMethod);
                facts.Methods.Add(new(CilOperation.Call, calledMethod));
                continue;
            }
            if (calledMethod?.Definition.NativeCallback is not null)
            {
                throw new CompilerException(new(
                    DiagnosticCode.NativeInterop,
                    "An UnmanagedCallersOnly method cannot be invoked directly from managed code.",
                    calledMethod.CanonicalName));
            }
            var precedingConstraintType = instructionIndex > 0 &&
                instructions[instructionIndex - 1].Operation == CilOperation.Constrained
                    ? ((CilOperand.TypeIdentity)instructions[instructionIndex - 1].Operand).Value
                    : null;
            // A call that names a method whose behavior depends on its receiver's exact type,
            // without a constrained prefix that names it (a struct's base.Equals, or the body a
            // delegate to ValueType.Equals runs), dispatches on the receiver like a virtual call,
            // but always to the named method (ECMA-335 III.3.19).
            var receiverTyped = instruction.Operation == CilOperation.Call && calledMethod is not null &&
                precedingConstraintType is null &&
                intrinsics.TryGetIntrinsic(calledMethod.Definition.Key, out var intrinsic) &&
                RuntimeIntrinsicKinds.DependsOnReceiverType(intrinsic);
            if (calledMethod is not null &&
                (receiverTyped ||
                    instruction.Operation is CilOperation.CallVirtual or CilOperation.LoadVirtualFunction &&
                    calledMethod.Definition.IsVirtual &&
                    (!calledMethod.DeclaringType.IsValueType ||
                        instruction.Operation == CilOperation.LoadVirtualFunction) &&
                    precedingConstraintType?.IsValueType is not true))
            {
                var declaration = new DispatchDeclaration(
                    request.Method.CanonicalName,
                    instruction.Offset,
                    calledMethod,
                    instruction.Operation,
                    receiverBounds.Resolve(request, instructionIndex, calledMethod))
                {
                    CallSite = instruction.CallSite,
                };
                facts.Dispatches.Add(new(
                    dispatchSiteKeys.Build(request.Method.CanonicalName, instruction.Offset),
                    declaration));
                continue;
            }
            if (instruction.Operation is
                CilOperation.CastClass or
                CilOperation.IsInstance or
                CilOperation.UnboxAny)
            {
                var castType = typeOperands.Resolve(instruction, request.Method);
                var nullableUnderlyingType = nullableTypes.Resolve(castType);
                if (instruction.Operation != CilOperation.UnboxAny ||
                    !castType.IsValueType ||
                    nullableUnderlyingType is not null)
                {
                    var membershipType = nullableUnderlyingType ?? castType;
                    facts.RuntimeTypes.Add(membershipType);
                    facts.ConstructedTypes.Add(membershipType);
                    if (castType.Shape is CliTypeShape.SzArray or CliTypeShape.Array)
                    {
                        facts.AllocatedTypes.Add(castType);
                    }
                }
            }

            if (instruction.Operand is CilOperand.UserString literal)
            {
                facts.Strings.Add(literal.Value);
                var stringType = typeFinder.FindType("System.String", "a string literal");
                facts.Types.Add(stringType.Key);
                facts.AllocatedTypes.Add(typeIdentities.GetTypeIdentity(stringType.Key));
            }
            else if (instruction.Operand is CilOperand.Entity entity)
            {
                facts.Entities.Add(new(instruction.Operation, entity.Key));
            }
            else if (instruction.Operand is CilOperand.MethodInstance target)
            {
                facts.Methods.Add(new(instruction.Operation, target.Value));
            }
            else if (instruction.Operand is CilOperand.FieldInstance field)
            {
                facts.Fields.Add(field.Value);
            }
            else if (instruction.Operand is CilOperand.TypeIdentity type)
            {
                var runtimeType = instruction.Operation is
                        CilOperation.CastClass or
                        CilOperation.IsInstance or
                        CilOperation.UnboxAny
                    ? nullableTypes.Resolve(type.Value) ?? type.Value
                    : type.Value;
                facts.RuntimeTypes.Add(runtimeType);
                if (_typeObjects.Classify(instruction)) facts.TypeObjects.Add(runtimeType);
                facts.ConstructedTypes.Add(runtimeType);
                if (instruction.Operation is (CilOperation.CastClass or CilOperation.IsInstance) &&
                    type.Value.Shape is (CliTypeShape.SzArray or CliTypeShape.Array))
                {
                    facts.AllocatedTypes.Add(type.Value);
                }
            }
        }
        return groups[0].Analysis() with { Guarded = [.. groups.Skip(1).Select(static group => group.Analysis())] };
    }

    // The filter a retrieval names: its type argument (GetCustomAttributes<T>), or the typeof(X) its Type argument is
    // pushed by, where the arguments after it are plain pushes. Null where the IL does not say.
    private static CliTypeIdentity? RetrievalFilter(MethodInstanceModel query, ImmutableArray<CilInstruction> instructions,
        int call)
    {
        if (query.MethodArguments is [var generic]) return generic;
        var parameters = query.Signature.ParameterSignatureTypes;
        var filterParameter = -1;
        for (var index = 0; index < parameters.Length; index++)
        {
            if (parameters[index].FullName == "System.Type")
            {
                filterParameter = index;
                break;
            }
        }
        if (filterParameter < 0) return null;
        var after = parameters.Length - filterParameter - 1;
        var producer = call - 1;
        for (; after > 0 && producer >= 0; producer--, after--)
        {
            if (instructions[producer].Operation is not (CilOperation.LoadInt32 or CilOperation.LoadLocal or
                CilOperation.LoadArgument or CilOperation.LoadNull))
            {
                return null;
            }
        }
        return after == 0 && producer >= 0 && instructions[producer] is
        { Operation: CilOperation.MaterializeType, Operand: CilOperand.TypeIdentity { Value: var named } }
                ? named
                : null;
    }

    // The facts the instructions of one part of a body add: the part outside every guarded region, or one region's.
    private sealed class Facts
    {
        internal ImmutableArray<CliTypeIdentity>.Builder RuntimeTypes { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        internal ImmutableArray<CliTypeIdentity>.Builder TypeObjects { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        internal ImmutableArray<CliTypeIdentity>.Builder ConstructedTypes { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        internal ImmutableArray<CliTypeIdentity>.Builder AllocatedTypes { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        internal ImmutableArray<EntityKey>.Builder Types { get; } = ImmutableArray.CreateBuilder<EntityKey>();
        internal ImmutableArray<string>.Builder Strings { get; } = ImmutableArray.CreateBuilder<string>();
        internal ImmutableArray<ReachabilityMethodReference>.Builder Methods { get; } =
            ImmutableArray.CreateBuilder<ReachabilityMethodReference>();
        internal ImmutableArray<ReachabilityEntityReference>.Builder Entities { get; } =
            ImmutableArray.CreateBuilder<ReachabilityEntityReference>();
        internal ImmutableArray<FieldInstanceModel>.Builder Fields { get; } = ImmutableArray.CreateBuilder<FieldInstanceModel>();
        internal ImmutableArray<MethodInstanceModel>.Builder MethodDescriptors { get; } =
            ImmutableArray.CreateBuilder<MethodInstanceModel>();
        internal ImmutableArray<FieldInstanceModel>.Builder FieldDescriptors { get; } =
            ImmutableArray.CreateBuilder<FieldInstanceModel>();
        internal ImmutableArray<ReachabilityDispatch>.Builder Dispatches { get; } = ImmutableArray.CreateBuilder<ReachabilityDispatch>();
        internal ImmutableArray<MethodInstanceModel>.Builder CallableMethods { get; } =
            ImmutableArray.CreateBuilder<MethodInstanceModel>();
        internal ImmutableArray<MethodInstanceModel>.Builder NativeCallbacks { get; } =
            ImmutableArray.CreateBuilder<MethodInstanceModel>();
        internal ImmutableArray<ManagedCallSite>.Builder CallSites { get; } = ImmutableArray.CreateBuilder<ManagedCallSite>();
        internal ImmutableArray<CliTypeIdentity>.Builder LookedUpDefinitions { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        internal bool LooksUpUnknownDefinition { get; set; }
        internal bool RequiresTypeFacts { get; set; }
        internal bool RequiresGenericArguments { get; set; }
        internal bool RequiresDeclaringTypes { get; set; }
        internal bool RequiresGenericDefinitions { get; set; }
        internal bool RequiresAssemblies { get; set; }
        internal bool RequiresElementTypes { get; set; }
        internal bool RequiresTypeAttributes { get; set; }
        internal bool RequiresInterfaces { get; set; }
        internal bool RequiresNullableUnderlyingTypes { get; set; }
        internal bool RequiresMemberNames { get; set; }
        internal bool RequiresManifestResources { get; set; }
        internal bool RequiresAssemblyNames { get; set; }
        internal bool RequiresAssemblyEnumeration { get; set; }

        internal ReachabilityInstructionAnalysis Analysis() => new(
            RuntimeTypes.ToImmutable(),
            ConstructedTypes.ToImmutable(),
            AllocatedTypes.ToImmutable(),
            Types.ToImmutable(),
            Strings.ToImmutable(),
            Methods.ToImmutable(),
            Entities.ToImmutable(),
            Fields.ToImmutable(),
            Dispatches.ToImmutable(),
            CallableMethods.ToImmutable(),
            CallSites.ToImmutable())
        {
            TypeObjects = TypeObjects.ToImmutable(),
            MethodDescriptors = MethodDescriptors.ToImmutable(),
            FieldDescriptors = FieldDescriptors.ToImmutable(),
            RequiresTypeFacts = RequiresTypeFacts,
            RequiresGenericArguments = RequiresGenericArguments,
            RequiresDeclaringTypes = RequiresDeclaringTypes,
            RequiresGenericDefinitions = RequiresGenericDefinitions,
            RequiresAssemblies = RequiresAssemblies,
            RequiresElementTypes = RequiresElementTypes,
            RequiresNullableUnderlyingTypes = RequiresNullableUnderlyingTypes,
            LookedUpDefinitions = LookedUpDefinitions.ToImmutable(),
            LooksUpUnknownDefinition = LooksUpUnknownDefinition,
            RequiresTypeAttributes = RequiresTypeAttributes,
            RequiresInterfaces = RequiresInterfaces,
            RequiresMemberNames = RequiresMemberNames,
            RequiresManifestResources = RequiresManifestResources,
            RequiresAssemblyNames = RequiresAssemblyNames,
            RequiresAssemblyEnumeration = RequiresAssemblyEnumeration,
            NativeCallbacks = NativeCallbacks.ToImmutable(),
        };
    }
}
