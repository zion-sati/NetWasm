// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IInvariantRunReader
{
    // The invariant run the instruction at index ends, given the runs on the stack below it (null where a value is not
    // one) of which it pops pops: a leaf, a field or static read, a reference read from an array element, a type test,
    // or an operation that cannot throw of the adjacent runs on top of the stack. Null otherwise.
    InvariantRun? Read(ReadHoistingMethod method, int index, List<InvariantRun?> stack, int pops, LoopReadEffects effects);
}

internal sealed class InvariantRunReader(
    IFieldContainers containers, IFieldStorageClassifier storage, IFieldRepository fields, ITypeRepository types)
    : IInvariantRunReader
{
    private readonly IFieldContainers _containers = containers ?? throw new ArgumentNullException(nameof(containers));
    private readonly IFieldStorageClassifier _storage = storage ?? throw new ArgumentNullException(nameof(storage));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    // The canonical name of the type that declares the field: a field of a generic instantiation names it, and a field
    // definition's declaring type definition gives it. FieldOperand.Describe took the operand, so it is one of the two.
    private string DeclaringType(CilOperand operand) => operand is CilOperand.FieldInstance { Value.DeclaringType: var declaring }
        ? declaring.CanonicalName
        : CliTypeIdentity.FromDefinition(_types.GetTypeDefinition(_fields.GetField(((CilOperand.Entity)operand).Key).DeclaringType))
            .CanonicalName;

    private bool MayOverwrite(LoopReadEffects effects, FieldContainer container, CliTypeIdentity type, FieldOwner? owner)
    {
        var held = _storage.Classify(type);
        return effects.Overwrites.Values.Any(overwrite => overwrite.MayChange(container, held, owner));
    }

    public InvariantRun? Read(ReadHoistingMethod method, int index, List<InvariantRun?> stack, int pops, LoopReadEffects effects)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(stack);
        ArgumentNullException.ThrowIfNull(effects);
        var instruction = method.Instructions[index];
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32:
                return InvariantRun.Leaf(index, Primitive(CliValueKind.I4));
            case CilOperation.LoadInt64:
                return InvariantRun.Leaf(index, Primitive(CliValueKind.I8));
            case CilOperation.LoadFloat32:
                return InvariantRun.Leaf(index, Primitive(CliValueKind.F4));
            case CilOperation.LoadFloat64:
                return InvariantRun.Leaf(index, Primitive(CliValueKind.F8));
            case CilOperation.LoadNull:
                return InvariantRun.Leaf(index, null);
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                var slot = (instruction.Operation == CilOperation.LoadArgument, ((CilOperand.Index)instruction.Operand).Value);
                return effects.WrittenSlots.Contains(slot) ? null : InvariantRun.Leaf(index, method.SlotType(slot));
            case CilOperation.LoadStaticField:
                if (effects.ChangesEveryField || method.Volatile(index) ||
                    FieldOperand.Describe(instruction.Operand, _fields) is not { } statics ||
                    effects.StoredFields.Contains(statics.Definition) || method.Addressed.Contains(statics.Definition) ||
                    MayOverwrite(effects, FieldContainer.Object, statics.Type, null) ||
                    Stored(statics.Type) is not { } staticType)
                {
                    return null;
                }
                return new InvariantRun(index, index, staticType, [statics.DeclaringType], [], Height: 1, Worth: true, ReadsFields: true,
                    Typed: true);
            case CilOperation.LoadField:
                // A slot's field read: the slot's load is the leaf just below. A volatile or unaligned read keeps its place:
                // its prefix stands between the two.
                if (effects.ChangesEveryField ||
                    stack[^1] is not { Start: var receiver, End: var loaded } owner || receiver != loaded || loaded != index - 1 ||
                    method.Instructions[receiver].Operation is not (CilOperation.LoadLocal or CilOperation.LoadArgument) ||
                    FieldOperand.Describe(instruction.Operand, _fields) is not { } field ||
                    effects.StoredFields.Contains(field.Definition) || method.Addressed.Contains(field.Definition) ||
                    Stored(field.Type) is not { } fieldType)
                {
                    return null;
                }
                Slot ownerSlot = (method.Instructions[receiver].Operation == CilOperation.LoadArgument,
                    ((CilOperand.Index)method.Instructions[receiver].Operand).Value);
                if (MayOverwrite(effects, _containers.Of(method.Body, ownerSlot, instruction.Operand), field.Type,
                        new FieldOwner(ownerSlot, field.DeclaringDefinition)))
                {
                    return null;
                }
                // A value-type slot holds its fields, so it cannot be null.
                ImmutableHashSet<Slot> receivers = owner.Type is { IsValueType: true } ? [] : [ownerSlot];
                // The slot is declared as the field's type, so the object it holds has the field.
                var declared = owner.Type is { Shape: CliTypeShape.ManagedByReference, ElementType: { } element } ? element : owner.Type;
                var typed = declared is not null && declared.CanonicalName == DeclaringType(instruction.Operand);
                return new InvariantRun(receiver, index, fieldType, [], receivers, Height: 1, Worth: true, ReadsFields: true,
                    Typed: typed);
            case CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElement:
                // A reference an array element holds, at an index the loop never changes, where nothing in the loop
                // may store one to an array element. ldelem names the element type; ldelem.ref takes the array's.
                if (effects.ChangesReferenceElements) return null;
                var named = instruction.Operation == CilOperation.LoadArrayElement
                    ? ((CilOperand.TypeIdentity)instruction.Operand).Value
                    : null;
                return Operation(method, index, stack, pops, operands =>
                        operands[0].Type is { Shape: CliTypeShape.SzArray } array &&
                        operands[1].Type?.StackKind is CliValueKind.I4 or CliValueKind.NativeInt &&
                        (named ?? array.ElementType!) is { StackKind: CliValueKind.ManagedReference } read
                            ? Stored(read)
                            : null,
                    worth: true) is { } elements
                    ? elements with { ReadsElements = true }
                    : null;
            case CilOperation.IsInstance:
                // The tested type, as the local's: a reference type (an object reference on the stack) the value is null or
                // an instance of. A value type's test pushes a box, not the type.
                return instruction.Operand is CilOperand.TypeIdentity { Value: { ContainsGenericParameters: false } tested } &&
                    tested.StackKind == CliValueKind.ManagedReference
                        ? Operation(method, index, stack, pops, operands => operands[0].Type is { IsValueType: false } ? tested : null,
                            worth: true)
                        : null;
            case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned:
                return Operation(method, index, stack, pops, static _ => Primitive(CliValueKind.I4), worth: false);
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
                CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.Negate or CilOperation.OnesComplement:
                return Operation(method, index, stack, pops, static operands => Integer(operands), worth: false);
            case CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned:
                return Operation(method, index, stack, pops, static operands =>
                    operands[1].Type?.StackKind == CliValueKind.I4 ? Integer(operands[..1]) : null, worth: false);
            case CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned:
                return Operation(method, index, stack, pops, static operands =>
                    Integer(operands) is not null ? Primitive(CliValueKind.I4) : null, worth: false);
            case CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned:
                return Operation(method, index, stack, pops, static operands =>
                    Integer(operands) is not null ? Primitive(CliValueKind.I8) : null, worth: false);
            default:
                return null;
        }
    }

    // An operation of the runs on top of the stack, when they are all invariant and follow each other with nothing
    // but nops between them and the operation. Each operation the rules type pops at least one value.
    private static InvariantRun? Operation(ReadHoistingMethod method, int index, List<InvariantRun?> stack, int pops, Func<InvariantRun[], CliTypeIdentity?> type,
        bool worth)
    {
        var operands = new InvariantRun[pops];
        for (var operand = 0; operand < pops; operand++)
        {
            if (stack[stack.Count - pops + operand] is not { } run) return null;
            operands[operand] = run;
        }
        for (var operand = 0; operand < pops; operand++)
        {
            var next = operand + 1 < pops ? operands[operand + 1].Start : index;
            if (method.Sequence.Next(operands[operand].End) != next) return null;
        }
        if (type(operands) is not { } result) return null;
        return new InvariantRun(operands[0].Start, index, result,
            [.. operands.SelectMany(static operand => operand.Statics)],
            [.. operands.SelectMany(static operand => operand.Receivers)],
            Height: Math.Max(1, operands.Select(static (operand, position) => position + operand.Height).Max()),
            Worth: worth || operands.Any(static operand => operand.Worth),
            ReadsFields: operands.Any(static operand => operand.ReadsFields),
            Typed: operands.All(static operand => operand.Typed))
        {
            ReadsElements = operands.Any(static operand => operand.ReadsElements),
            Operands = [.. operands],
        };
    }

    // The integer kind every operand has, as a local's type; null for another kind or a mix.
    private static CliTypeIdentity? Integer(InvariantRun[] operands) =>
        operands[0].Type?.StackKind is var kind and (CliValueKind.I4 or CliValueKind.I8) &&
        operands.All(operand => operand.Type?.StackKind == kind)
            ? Primitive(kind!.Value)
            : null;

    private static CliTypeIdentity Primitive(CliValueKind kind) => kind switch
    {
        CliValueKind.I4 => CliTypeIdentity.Primitive("i4", kind),
        CliValueKind.I8 => CliTypeIdentity.Primitive("i8", kind),
        CliValueKind.F4 => CliTypeIdentity.Primitive("f4", kind),
        _ => CliTypeIdentity.Primitive("f8", kind),
    };

    // The type a local holding a read value is declared with: the stack's number type, or a reference type with no generic
    // parameter in it. No type with a reference's stack kind is a value type or a pointer, and FieldOperand gives no
    // modified type.
    private static CliTypeIdentity? Stored(CliTypeIdentity type) => type.StackKind switch
    {
        CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 => Primitive(type.StackKind),
        CliValueKind.ManagedReference when !type.ContainsGenericParameters => type,
        _ => null,
    };
}
