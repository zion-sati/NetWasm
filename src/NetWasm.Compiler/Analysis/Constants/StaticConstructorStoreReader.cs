// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// Reads a static constructor's stores in its own type's static fields: the constants it stores before running
// anything else, a constant load and its store each running nothing, less any field it stores or addresses again
// later; the fields every store of which stores zero, wherever in the constructor; and whether the leading stores
// and a return are all it does, with no handler. A constructor that cannot be decoded stores nothing this can know
// of and is not complete. Each type is read once.
internal sealed class StaticConstructorStoreReader(
    IFieldRepository fields,
    IMethodRepository methods,
    ICalleeMethodBodyReader methodBodies,
    IBranchTargetFinder branchTargets) : IStaticConstructorStoreReader
{
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    private readonly ConcurrentDictionary<EntityKey, StaticConstructorStores> _stores = new();

    public StaticConstructorStores Read(TypeDefinitionModel owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return _stores.GetOrAdd(owner.Key, static (_, state) => state.Self.Find(state.Owner), (Self: this, Owner: owner));
    }

    private StaticConstructorStores Find(TypeDefinitionModel owner)
    {
        if (owner.FindStaticConstructor(methods) is not { } constructorKey) return Nothing(complete: true);
        var constructor = methods.GetMethod(constructorKey);
        // A constructor that cannot be decoded stores nothing this reader can know of.
        if (!methodBodies.TryReadMethodBody(constructor, out var body)) return Nothing(complete: false);
        var operations = body.Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var stored = new Dictionary<EntityKey, StoredConstant>();
        var pending = (StoredConstant?)null;
        var leading = 0;
        while (leading < operations.Length && Leading(operations[leading])) leading++;
        // A constant waiting for its store belongs to what follows.
        if (pending is not null) leading--;
        foreach (var operation in operations[leading..])
        {
            if (operation.Operation is CilOperation.StoreStaticField or CilOperation.LoadStaticFieldAddress)
            {
                stored.Remove(CilOperands.FieldKey(operation.Operand));
            }
        }
        return new(stored, ZeroFields(body, operations), operations.Length != 0 && leading == operations.Length - 1 &&
            operations[^1].Operation == CilOperation.Return && body.ExceptionRegions.IsEmpty);

        // A constant load, or its store to the owner's own static field: neither runs anything else.
        bool Leading(CilInstruction operation)
        {
            switch (operation)
            {
                case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 constant } when pending is null:
                    pending = new(CliValueKind.I4, constant.Value, 0);
                    return true;
                case { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 constant } when pending is null:
                    pending = new(CliValueKind.I8, constant.Value, 0);
                    return true;
                // Roslyn writes a small long as an int and a widening.
                case { Operation: CilOperation.ConvertInt64 } when pending is { Kind: CliValueKind.I4 } value:
                    pending = value with { Kind = CliValueKind.I8 };
                    return true;
                case { Operation: CilOperation.ConvertInt64Unsigned } when pending is { Kind: CliValueKind.I4 } value:
                    pending = new(CliValueKind.I8, (uint)value.Integer, 0);
                    return true;
                // The evaluation stack holds every float as F, whatever its width.
                case { Operation: CilOperation.LoadFloat32, Operand: CilOperand.ConstantF4 constant } when pending is null:
                    pending = new(CliValueKind.F8, 0, constant.Value);
                    return true;
                case { Operation: CilOperation.LoadFloat64, Operand: CilOperand.ConstantF8 constant } when pending is null:
                    pending = new(CliValueKind.F8, 0, constant.Value);
                    return true;
                case { Operation: CilOperation.LoadNull } when pending is null:
                    pending = new(CliValueKind.ManagedReference, 0, 0);
                    return true;
                // A literal is one object, the same every time, laid out before the program runs: storing it runs nothing.
                case { Operation: CilOperation.LoadString, Operand: CilOperand.UserString literal } when pending is null:
                    pending = new(CliValueKind.ManagedReference, 0, 0, literal.Value);
                    return true;
                case { Operation: CilOperation.StoreStaticField } when pending is { } value &&
                    fields.GetField(CilOperands.FieldKey(operation.Operand)) is var target &&
                    target.DeclaringType == owner.Key:
                    stored[target.Key] = value;
                    pending = null;
                    return true;
                default:
                    return false;
            }
        }
    }

    // The owner's fields every store of which stores zero: the load just before each store, past nops, pushes zero
    // and no branch or handler enters between them, where another path's value could arrive; and nothing takes the
    // field's address.
    private HashSet<EntityKey> ZeroFields(CilMethodBody body, CilInstruction[] operations)
    {
        var entries = _branchTargets.Find(body.Instructions).ToList();
        foreach (var region in body.ExceptionRegions)
        {
            entries.Add(region.HandlerOffset);
            if (region.FilterOffset is { } filter) entries.Add(filter);
        }
        entries.Sort();
        var zero = new Dictionary<EntityKey, bool>();
        for (var index = 0; index < operations.Length; index++)
        {
            var operation = operations[index];
            if (operation.Operation is not (CilOperation.StoreStaticField or CilOperation.LoadStaticFieldAddress)) continue;
            var key = CilOperands.FieldKey(operation.Operand);
            var stored = operation.Operation == CilOperation.StoreStaticField && index > 0 &&
                IsZero(operations[index - 1]) && !Entered(entries, operations[index - 1].Offset, operation.Offset);
            zero[key] = zero.GetValueOrDefault(key, true) && stored;
        }
        return [.. zero.Where(static pair => pair.Value).Select(static pair => pair.Key)];

        // Whether a branch or handler enters (after, through]: a value could arrive there from another path.
        static bool Entered(List<int> entries, int after, int through)
        {
            var at = entries.BinarySearch(after + 1);
            if (at < 0) at = ~at;
            return at < entries.Count && entries[at] <= through;
        }
    }

    private static StaticConstructorStores Nothing(bool complete) =>
        new(new Dictionary<EntityKey, StoredConstant>(), new HashSet<EntityKey>(), complete);

    private static bool IsZero(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } =>
            method.Definition is { IsStatic: true, Signature.ParameterTypes.Length: 0 } &&
            method.DeclaringType.FullName is { } owner && NetWasmPlatformChecks.IsNeverTrueParameterlessCall(owner, method.Definition.Name),
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } } => true,
        { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: 0 } } => true,
        { Operation: CilOperation.LoadNull } => true,
        // +0.0 only: -0.0 is not the zero a field starts as.
        { Operation: CilOperation.LoadFloat32, Operand: CilOperand.ConstantF4 { Value: var single } } =>
            BitConverter.SingleToInt32Bits(single) == 0,
        { Operation: CilOperation.LoadFloat64, Operand: CilOperand.ConstantF8 { Value: var real } } =>
            BitConverter.DoubleToInt64Bits(real) == 0,
        _ => false,
    };
}
