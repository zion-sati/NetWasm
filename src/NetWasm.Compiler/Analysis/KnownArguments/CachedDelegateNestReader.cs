// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// Strategy: only code that can name a field writes it. A field that only one nest of types can name (the field is private,
// or its type or a type that type is nested in is nested private) is written only by the methods of that nest, so reading
// all of them finds every write. Each write must be stsfld of a new delegate, as `ldftn M; newobj D::.ctor; [dup;] stsfld F`
// with nothing branching in after the ldftn, or as `c; c; ldftn M; newobj D::.ctor; [dup; [stloc;]] stfld F` with nothing
// branching in after the first c, and every other instruction that names the field must be ldsfld or ldfld. The nest's
// methods name a field of a generic type through their own type parameters, as `Over<T>` stores `<>c__0<!!0>.F` over
// `<>c__0<!!0>.M`, so a write is kept in the terms of the field's type, `<>c__0<!0>.M`, with the reader's arguments put in
// at the end (CachedDelegateFieldClassifier). A nest with a body that cannot be read is declined whole, and so is a field an
// UnsafeAccessor exposes, since the accessor's callers read and write it without naming it. Another assembly cannot name a
// private field (MetadataCrossAssemblyPrivateAccessValidator rejects it), and NetWasm sets no field by reflection. The same
// reading finds the static fields that a load outside the caching code (ICachedDelegateWindowFinder) names. Each nest is
// read once per compile.
internal sealed class CachedDelegateNestReader(
    IFieldRepository fields,
    ITypeRepository types,
    IMethodRepository methods,
    INestedTypeResolver nestedTypes,
    IUnsafeAccessorFieldExposure accessorFields,
    ICalleeMethodBodyReader bodies,
    ICalledMethodResolver calledMethods,
    INonFallthroughEntryFinder entries,
    ICachedDelegateWindowFinder windows) : ICachedDelegateNestReader
{
    private const int VisibilityMask = 0x7;
    private const int NestedPrivate = 0x3;
    private const int FieldTable = 0x04;

    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly INestedTypeResolver _nestedTypes = nestedTypes ?? throw new ArgumentNullException(nameof(nestedTypes));
    private readonly IUnsafeAccessorFieldExposure _accessorFields = accessorFields ?? throw new ArgumentNullException(nameof(accessorFields));
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ICachedDelegateWindowFinder _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly ConcurrentDictionary<EntityKey, Lazy<CachedDelegateNest?>> _nests = new();

    public CachedDelegateNest? Read(EntityKey field) =>
        Root(_fields.GetField(field)) is { } root ? _nests.GetOrAdd(root, key => new(() => ReadNest(key))).Value : null;

    // The type whose nest alone can name the field, or null when code outside one nest can, or an accessor reaches it.
    private EntityKey? Root(FieldDefinitionModel field)
    {
        var type = _types.GetTypeDefinition(field.DeclaringType);
        if (_accessorFields.Exposes(new FieldInstanceModel(field, CliTypeIdentity.FromDefinition(type), field.SignatureType)))
        {
            return null;
        }
        if (field.IsPrivate)
        {
            return type.Key;
        }
        for (var current = type; ; current = _types.GetTypeDefinition(current.DeclaringType.Value))
        {
            if ((current.Attributes & VisibilityMask) == NestedPrivate)
            {
                return current.DeclaringType;
            }
            if (current.DeclaringType is null)
            {
                return null;
            }
        }
    }

    // Null when a body of the nest cannot be read.
    private CachedDelegateNest? ReadNest(EntityKey root)
    {
        var stores = new Dictionary<EntityKey, CachedDelegateStore?>();
        var loadedElsewhere = new HashSet<EntityKey>();
        var pending = new Stack<EntityKey>([root]);
        while (pending.TryPop(out var typeKey))
        {
            foreach (var nested in _nestedTypes.NestedIn(typeKey))
            {
                pending.Push(nested);
            }
            foreach (var methodKey in _types.GetTypeDefinition(typeKey).Methods)
            {
                var method = _methods.GetMethod(methodKey);
                if (!method.HasBody)
                {
                    continue;
                }
                if (!_bodies.TryReadMethodBody(method, out var body))
                {
                    return null;
                }
                Scan(body, stores, loadedElsewhere);
            }
        }
        return new(stores, loadedElsewhere);
    }

    private void Scan(CilMethodBody body, Dictionary<EntityKey, CachedDelegateStore?> stores, HashSet<EntityKey> loadedElsewhere)
    {
        IReadOnlySet<int>? entered = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (Field(instruction.Operand) is not { } field || instruction.Operation == CilOperation.LoadField)
            {
                continue;
            }
            if (instruction.Operation == CilOperation.LoadStaticField)
            {
                if (_windows.Find(body, index, entered ??= _entries.Find(body)) is null) loadedElsewhere.Add(field);
                continue;
            }
            var store = instruction.Operation is CilOperation.StoreStaticField or CilOperation.StoreField
                ? Stored(body, index, entered ??= _entries.Find(body))
                : null;
            stores[field] = store is not null && (!stores.TryGetValue(field, out var seen) || seen is not null && seen.IsSameAs(store)) ? store : null;
        }
    }

    // The delegate the store at `index` stores, when it stores a new one made from ldftn with nothing branching in, and, in a
    // field of an object, made over that object.
    private CachedDelegateStore? Stored(CilMethodBody body, int index, IReadOnlySet<int> entered)
    {
        var sequence = new InstructionSequence(body.Instructions);
        var isInstance = body.Instructions[index].Operation == CilOperation.StoreField;
        var creation = sequence.Previous(index);
        // A copy the method goes on with, left on the stack or kept in a local.
        if (isInstance && creation >= 1 && body.Instructions[creation].Operation == CilOperation.StoreLocal &&
            body.Instructions[sequence.Previous(creation)].Operation == CilOperation.Duplicate)
        {
            creation = sequence.Previous(creation);
        }
        if (creation >= 0 && body.Instructions[creation].Operation == CilOperation.Duplicate)
        {
            creation = sequence.Previous(creation);
        }
        var function = sequence.Previous(creation);
        if (function < 0 || body.Instructions[creation].Operation != CilOperation.NewObject ||
            body.Instructions[function].Operation != CilOperation.LoadFunction ||
            (isInstance ? OwnClosure(sequence, function) : function) is not { } start ||
            Enumerable.Range(start + 1, index - start).Any(position => entered.Contains(body.Instructions[position].Offset)) ||
            _calledMethods.Resolve(body.Instructions[creation]) is not { } constructor ||
            _calledMethods.Resolve(body.Instructions[function]) is not { } method ||
            Parameters(body.Method, body.Instructions[index].Operand) is not var (typeParameters, methodParameters) ||
            !isInstance && !IsOwn(sequence, function, body.Instructions[index].Operand, entered))
        {
            return null;
        }
        return new CachedDelegateStore(constructor, method).With(typeParameters, methodParameters);
    }

    // What each type parameter of the method that writes a field is to the field's type, whose arguments there are given: its
    // parameter in that place, or a method's parameter, which no type the reader names has. Null when an argument is not a
    // parameter of the method's own, is given twice, or is left out: the write is then of some instantiations only, or of none named.
    private (ImmutableArray<CliTypeIdentity> Types, ImmutableArray<CliTypeIdentity> Methods)? Parameters(MethodDefinitionModel writer, CilOperand field)
    {
        var ownerArguments = CachedDelegateFieldOwner.Arguments(field);
        if (ownerArguments.Length != _types.GetTypeDefinition(_fields.GetField(CilOperands.FieldKey(field)).DeclaringType).GenericArity) return null;
        var unnamed = CliTypeIdentity.GenericParameter(method: true, 0);
        var types = Enumerable.Repeat(unnamed, _types.GetTypeDefinition(writer.DeclaringType).GenericArity).ToArray();
        var methods = Enumerable.Repeat(unnamed, writer.GenericArity).ToArray();
        for (var place = 0; place < ownerArguments.Length; place++)
        {
            var argument = ownerArguments[place];
            var parameters = argument.Shape switch
            {
                CliTypeShape.GenericTypeParameter => types,
                CliTypeShape.GenericMethodParameter => methods,
                _ => [],
            };
            if (parameters.Length == 0 || argument.GenericParameterIndex >= parameters.Length || !parameters[argument.GenericParameterIndex].Equals(unnamed)) return null;
            parameters[argument.GenericParameterIndex] = CliTypeIdentity.GenericParameter(method: false, place);
        }
        return ([.. types], [.. methods]);
    }

    // Whether the delegate a static field of a generic type keeps is made over null or an object of the same instantiation.
    private static bool IsOwn(InstructionSequence sequence, int function, CilOperand field, IReadOnlySet<int> entered)
    {
        var arguments = CachedDelegateFieldOwner.Arguments(field);
        if (arguments.IsEmpty) return true;
        var target = sequence.Previous(function);
        return target >= 0 && !entered.Contains(sequence.Instructions[function].Offset) &&
            (sequence.Instructions[target].Operation == CilOperation.LoadNull ||
             sequence.Instructions[target].Operation == CilOperation.LoadStaticField &&
             CachedDelegateFieldOwner.Arguments(sequence.Instructions[target].Operand).SequenceEqual(arguments));
    }

    // Where the loads of the object the delegate is stored in and made over start, when they load the same one.
    private static int? OwnClosure(InstructionSequence sequence, int function) =>
        ClosureLoad.Before(sequence, function) is { } target && ClosureLoad.Before(sequence, target.Start) is { } holder && holder.IsSameAs(target)
            ? holder.Start
            : null;

    private static EntityKey? Field(CilOperand operand) => operand switch
    {
        CilOperand.FieldInstance field => field.Value.Definition.Key,
        CilOperand.Entity { Key: var key } when (uint)key.MetadataToken >> 24 == FieldTable => key,
        _ => null,
    };
}
