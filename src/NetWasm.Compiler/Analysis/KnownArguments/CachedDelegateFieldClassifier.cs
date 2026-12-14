// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateFieldClassifier
{
    // Whether every write of the static field stores a new delegate the constructor makes over ldftn of the method, so a
    // value read from it is null or such a delegate.
    bool HoldsOnly(EntityKey field, MethodInstanceModel constructor, MethodInstanceModel method);
}

// Strategy: only code that can name a field writes it. A field that only one nest of types can name (the field is
// private, or its type or a type that type is nested in is nested private) is written only by the methods of that nest,
// so reading all of them finds every write. Each write must be stsfld of a new delegate, as
// `ldftn M; newobj D::.ctor; [dup;] stsfld F` with nothing branching in after the ldftn, and every other instruction
// that names the field must be ldsfld. A field of a generic type is declined: each instantiation has its own, and the
// nest's methods name it through their type parameters. A nest with a body that cannot be read is declined whole, and
// so is a field an UnsafeAccessor exposes, since the accessor's callers write it without naming it. Another assembly
// cannot name a private field (MetadataCrossAssemblyPrivateAccessValidator rejects it), and NetWasm sets no field by
// reflection. Each nest is read once per compile.
internal sealed class CachedDelegateFieldClassifier(
    IFieldRepository fields,
    ITypeRepository types,
    IMethodRepository methods,
    INestedTypeResolver nestedTypes,
    IUnsafeAccessorFieldExposure accessorFields,
    ICalleeMethodBodyReader bodies,
    ICalledMethodResolver calledMethods) : ICachedDelegateFieldClassifier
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
    private readonly ConcurrentDictionary<EntityKey, Lazy<Dictionary<EntityKey, Store?>?>> _nests = new();

    public bool HoldsOnly(EntityKey field, MethodInstanceModel constructor, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(method);
        var definition = _fields.GetField(field);
        return definition.IsStatic && Root(definition) is { } root &&
            _nests.GetOrAdd(root, key => new(() => Writes(key))).Value is { } writes &&
            writes.TryGetValue(field, out var store) &&
            store == new Store(constructor.CanonicalName, method.CanonicalName);
    }

    // The type whose nest alone can name the field, or null when code outside one nest can, or an accessor reaches it.
    private EntityKey? Root(FieldDefinitionModel field)
    {
        var type = _types.GetTypeDefinition(field.DeclaringType);
        if (type.GenericArity != 0 ||
            _accessorFields.Exposes(new FieldInstanceModel(field, CliTypeIdentity.FromDefinition(type), field.SignatureType)))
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

    // What each static field the nest names is written with: the one delegate every write makes, or null when a write
    // makes another or an instruction other than ldsfld names it. Null for the whole nest when a body cannot be read.
    private Dictionary<EntityKey, Store?>? Writes(EntityKey root)
    {
        var writes = new Dictionary<EntityKey, Store?>();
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
                Scan(body, writes);
            }
        }
        return writes;
    }

    private void Scan(CilMethodBody body, Dictionary<EntityKey, Store?> writes)
    {
        HashSet<int>? entered = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (Field(instruction.Operand) is not { } field || instruction.Operation == CilOperation.LoadStaticField)
            {
                continue;
            }
            var store = instruction.Operation == CilOperation.StoreStaticField
                ? Stored(body, index, entered ??= Entered(body))
                : null;
            writes[field] = store is not null && (!writes.TryGetValue(field, out var seen) || seen == store) ? store : null;
        }
    }

    // The delegate the stsfld at `index` stores, when it stores a new one made from ldftn with nothing branching in.
    private Store? Stored(CilMethodBody body, int index, HashSet<int> entered)
    {
        var creation = Previous(body, index);
        if (creation >= 0 && body.Instructions[creation].Operation == CilOperation.Duplicate)
        {
            creation = Previous(body, creation);
        }
        var function = Previous(body, creation);
        if (function < 0 || body.Instructions[creation].Operation != CilOperation.NewObject ||
            body.Instructions[function].Operation != CilOperation.LoadFunction ||
            Enumerable.Range(function + 1, index - function).Any(position => entered.Contains(body.Instructions[position].Offset)) ||
            _calledMethods.Resolve(body.Instructions[creation]) is not { } constructor ||
            _calledMethods.Resolve(body.Instructions[function]) is not { } method ||
            IsOpen(constructor) || IsOpen(method))
        {
            return null;
        }
        return new(constructor.CanonicalName, method.CanonicalName);
    }

    private static bool IsOpen(MethodInstanceModel method) =>
        method.DeclaringType.ContainsGenericParameters || method.MethodArguments.Any(static type => type.ContainsGenericParameters);

    // The index of the closest instruction before `index` that is no nop, or a negative one.
    private static int Previous(CilMethodBody body, int index)
    {
        do
        {
            index--;
        }
        while (index >= 0 && body.Instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    // The offsets control can reach other than from the instruction before: branch targets and protected region bounds.
    internal static HashSet<int> Entered(CilMethodBody body)
    {
        var entered = body.Instructions.SelectMany(static instruction => CilOperands.BranchTargets(instruction.Operand)).ToHashSet();
        foreach (var region in body.ExceptionRegions)
        {
            entered.UnionWith([region.TryOffset, region.TryOffset + region.TryLength, region.HandlerOffset,
                region.HandlerOffset + region.HandlerLength]);
            if (region.FilterOffset is { } filter)
            {
                entered.Add(filter);
            }
        }
        return entered;
    }

    private static EntityKey? Field(CilOperand operand) => operand switch
    {
        CilOperand.FieldInstance field => field.Value.Definition.Key,
        CilOperand.Entity { Key: var key } when (uint)key.MetadataToken >> 24 == FieldTable => key,
        _ => null,
    };

    private sealed record Store(string Constructor, string Method);
}
