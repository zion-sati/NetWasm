// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface ILocalAddressDereferenceFolder
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A primitive, enum or vector local or argument whose address is read or
// written through in the same block, or past a branch around a throw such as an
// inlined bounds check, as an inlined receiver, out parameter or
// defensive copy leaves it, or past a join that every path reaches with that
// address alone (StackValueOrigins), as an inlined callee's branches leave the
// address its caller pushed under them, is accessed as the variable: ldloca or ldarga
// followed by a load of the variable's own type, or of its primitive's value
// field, becomes ldloc or ldarg, and a store or initobj through it becomes
// stloc or starg. A vector local is read or written as any
// vector type of its width, as Unsafe.As views it, and its field read just
// after its address reads the local's lane. Once no address of a local remains it is no
// longer address-taken, so it needs no value-frame storage, and a method left
// with no such storage needs no frame. Runs after inlining, which turns those
// receivers and parameters into ldloca or ldarga of the caller's variable; an
// address-taken variable's loads and stores use the same storage as its address,
// so a partial fold changes nothing else. A narrow variable's stores fold only
// when all its accesses do, as its folded stores convert their value (Narrow).
internal sealed class LocalAddressDereferenceFolder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IVectorLaneFields lanes,
    IStackValueOriginAnalysis origins,
    bool enabled) : ILocalAddressDereferenceFolder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IVectorLaneFields _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !HasCandidate(body)) return body;

        var validated = _stacks.Validate(_graphs.Build(body));
        var entryStacks = validated.InstructionEntryStacks;
        var producers = new StackSlotProducers(body, entryStacks);
        // Where an access's address comes from across joins, analyzed only once a walk back stops at one.
        StackValueOrigins? origins = null;
        // The dups an access found across a join, whose two uses must be every use of their values.
        var joinedDuplicates = new HashSet<int>();
        var instructions = body.Instructions;
        var rewritten = instructions.ToBuilder();
        var changed = false;
        // A compound assignment reads and writes through a dup of the address.
        var duplicated = new Dictionary<int, List<int>>();
        // A narrow variable's folded stores convert their value first, and a narrow argument with a folded access
        // takes its width once at entry (Narrow).
        var before = new List<CilInstruction>?[instructions.Length];
        var narrowArguments = new SortedSet<int>();
        // The instructions each fold of a narrow variable rewrote, and whether it converts a stored value.
        var narrowFolds = new Dictionary<(CilOperation Load, int Index), List<(int[] Rewritten, bool Converts)>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            // A prefixed access keeps its memory semantics.
            if (index > 0 && instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned ||
                !entryStacks.TryGetValue(instruction.Offset, out var stack))
            {
                continue;
            }
            var slot = instruction.Operation switch
            {
                CilOperation.LoadObject or CilOperation.LoadField or CilOperation.InitializeObject => stack.Length - 1,
                CilOperation.StoreObject or CilOperation.StoreField => stack.Length - 2,
                _ => -1,
            };
            if (slot < 0) continue;
            if (producers.Find(index, slot, duplicates: true, acrossThrowPaths: true) is not { } found)
            {
                origins ??= _origins.Analyze(validated);
                if (Joined(origins, instructions, index, slot) is not { } joined) continue;
                found = joined;
                if (instructions[found].Operation == CilOperation.Duplicate) joinedDuplicates.Add(found);
            }
            // Unsafe.As over a vector variable's address views the same address as another vector type, which a
            // whole access then reads or writes as any vector of the variable's width.
            int? view = null;
            if (IsAddressView(instructions[found]) &&
                instruction.Operation is CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject &&
                producers.FindTop(found, acrossThrowPaths: true) is { } viewed)
            {
                view = found;
                found = viewed;
            }
            if ((instructions[found].Operation == CilOperation.Duplicate && view is null
                    ? producers.FindTop(found, acrossThrowPaths: true)
                    : found) is not { } producer ||
                Variable(body, instructions[producer]) is not { } variable ||
                view is not null && !IsVector(variable.Type) ||
                !Accesses(instruction, variable.Type))
            {
                continue;
            }
            if (instruction.Operation == CilOperation.LoadField && IsVector(variable.Type))
            {
                // A vector local's field reads its lane from the local's value,
                // which nothing can change between the address and the read
                // just after it.
                if (found == producer && producer == index - 1)
                {
                    rewritten[producer] = instructions[producer] with { Operation = variable.Load };
                    changed = true;
                }
                continue;
            }
            if (found != producer)
            {
                if (instruction.Operation != CilOperation.InitializeObject)
                {
                    (duplicated.TryGetValue(found, out var uses) ? uses : duplicated[found] = []).Add(index);
                }
                continue;
            }

            if (view is { } viewCall)
            {
                rewritten[viewCall] = instructions[viewCall] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
            if (instruction.Operation == CilOperation.InitializeObject)
            {
                // initobj stores the zero of the variable's type.
                if (Zero(variable.Type) is not { } zero) continue;
                rewritten[producer] = instructions[producer] with { Operation = zero.Operation, Operand = zero.Operand };
            }
            else
            {
                rewritten[producer] = instructions[producer] with
                {
                    Operation = CilOperation.Nop,
                    Operand = new CilOperand.None(),
                };
            }
            rewritten[index] = instruction with
            {
                Operation = instruction.Operation is CilOperation.LoadObject or CilOperation.LoadField
                    ? variable.Load
                    : variable.Store,
                Operand = new CilOperand.Index(variable.Index),
            };
            Narrow(variable, instruction.Operation, index, before, narrowArguments);
            Record(variable, narrowFolds, Converts(instruction.Operation), index, producer);
            changed = true;
        }
        // Both copies must become the local's load or store, or the other
        // would lose its address.
        foreach (var (duplicate, uses) in duplicated)
        {
            if (uses.Count != 2 ||
                joinedDuplicates.Contains(duplicate) && !(origins!.ConsumersOf(duplicate) is { } all && all.SetEquals(uses)))
            {
                continue;
            }
            var address = producers.FindTop(duplicate, acrossThrowPaths: true)!.Value;
            var variable = Variable(body, instructions[address])!.Value;
            rewritten[address] = instructions[address] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            rewritten[duplicate] = instructions[duplicate] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            foreach (var use in uses)
            {
                rewritten[use] = instructions[use] with
                {
                    Operation = instructions[use].Operation is CilOperation.LoadObject or CilOperation.LoadField
                        ? variable.Load
                        : variable.Store,
                    Operand = new CilOperand.Index(variable.Index),
                };
                Narrow(variable, instructions[use].Operation, use, before, narrowArguments);
            }
            Record(variable, narrowFolds, uses.Exists(use => Converts(instructions[use].Operation)),
                [address, duplicate, .. uses]);
            changed = true;
        }
        // A narrow variable whose address an access that did not fold still takes stays in memory, where a store
        // truncates and a load extends by the variable's type: converting its folded stores' values would be work for
        // nothing, and folding them without the conversion would leave a stored value untruncated once a later pass
        // removed its last address. Its stores stay stores through its address, with a compound assignment's read;
        // its other reads fold, as they read the memory, and an argument read there, from its frame copy, takes no
        // width at entry.
        var addressed = Addressed(rewritten);
        foreach (var (variable, folds) in narrowFolds)
        {
            if (!addressed.Contains(variable)) continue;
            foreach (var (undone, converts) in folds)
            {
                if (!converts) continue;
                foreach (var index in undone)
                {
                    rewritten[index] = instructions[index];
                    before[index] = null;
                }
            }
            if (variable.Load == CilOperation.LoadArgument) narrowArguments.Remove(variable.Index);
            changed = false;
        }
        for (var index = 0; index < instructions.Length && !changed; index++)
        {
            changed = rewritten[index] != instructions[index];
        }
        if (!changed) return body;
        var folded = body with { Instructions = rewritten.ToImmutable() };
        if (narrowArguments.Count == 0 && Array.TrueForAll(before, static list => list is null))
        {
            return folded;
        }
        var replacements = new List<CilInstruction>[instructions.Length];
        for (var index = 0; index < instructions.Length; index++)
        {
            replacements[index] = [.. before[index] ?? [], folded.Instructions[index]];
        }
        var entry = new List<CilInstruction>();
        foreach (var argument in narrowArguments)
        {
            var type = Argument(body, argument)!;
            entry.Add(new CilInstruction(0, 1, CilOperation.LoadArgument, new CilOperand.Index(argument)));
            entry.Add(Narrowing(type)!);
            entry.Add(new CilInstruction(0, 1, CilOperation.StoreArgument, new CilOperand.Index(argument)));
        }
        return RenumberedInstructions.Splice(folded, replacements, entry);
    }

    // The instruction that pushed the address in the access's slot on every path into the join before it, where the
    // access is the only instruction that takes it; a dup's two uses are checked once both are found.
    private static int? Joined(StackValueOrigins origins, ImmutableArray<CilInstruction> instructions, int access, int slot) =>
        origins.Producer(access, slot) is { } producer &&
        (instructions[producer].Operation == CilOperation.Duplicate ||
            origins.ConsumersOf(producer) is { Count: 1 })
            ? producer
            : null;

    // A narrow variable in memory holds only the bytes of its type: a store through its address truncates the value,
    // and an address-taken argument, framed at entry, reads back its caller's value truncated, by ldarg as well. Its
    // folded store converts the value first, and an argument with a folded access takes its width once at entry, so
    // every read of it sees what its frame copy would hold. A narrow local is stored only through its address or by
    // stloc of a value of its type, so its folded load needs nothing.
    private static void Narrow(
        (int Index, CliTypeIdentity Type, CilOperation Load, CilOperation Store) variable,
        CilOperation access,
        int index,
        List<CilInstruction>?[] before,
        SortedSet<int> narrowArguments)
    {
        if (Narrowing(variable.Type) is not { } conversion) return;
        if (Converts(access))
        {
            (before[index] ??= []).Add(conversion);
        }
        if (variable.Load == CilOperation.LoadArgument)
        {
            narrowArguments.Add(variable.Index);
        }
    }

    // Records the instructions a fold of a narrow variable rewrote, and whether it converts a stored value.
    private static void Record(
        (int Index, CliTypeIdentity Type, CilOperation Load, CilOperation Store) variable,
        Dictionary<(CilOperation Load, int Index), List<(int[] Rewritten, bool Converts)>> narrowFolds,
        bool converts,
        params int[] rewritten)
    {
        if (Narrowing(variable.Type) is null) return;
        var key = (variable.Load, variable.Index);
        (narrowFolds.TryGetValue(key, out var folds) ? folds : narrowFolds[key] = []).Add((rewritten, converts));
    }

    // Whether a folded access converts its value first (Narrow).
    private static bool Converts(CilOperation access) => access is CilOperation.StoreObject or CilOperation.StoreField;

    // The variables whose address an instruction still takes, by their load and index.
    private static HashSet<(CilOperation Load, int Index)> Addressed(IEnumerable<CilInstruction> instructions)
    {
        var addressed = new HashSet<(CilOperation, int)>();
        foreach (var instruction in instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var index } })
            {
                addressed.Add((instruction.Operation == CilOperation.LoadLocalAddress ? CilOperation.LoadLocal : CilOperation.LoadArgument, index));
            }
        }
        return addressed;
    }

    // conv.u1, conv.i1, conv.u2 or conv.i2 for a narrow type, as its accesses through an address extend it.
    private static CilInstruction? Narrowing(CliTypeIdentity type) => Width(type) switch
    {
        "u1" => Conversion(8, unsigned: true),
        "i1" => Conversion(8, unsigned: false),
        "u2" => Conversion(16, unsigned: true),
        "i2" => Conversion(16, unsigned: false),
        _ => null,
    };

    private static CilInstruction Conversion(int bits, bool unsigned) =>
        new(0, 1, CilOperation.ConvertNumeric, new CilOperand.NumericConversion(bits, unsigned, false, false, false));

    private static bool HasCandidate(CilMethodBody body)
    {
        foreach (var instruction in body.Instructions)
        {
            if (Variable(body, instruction) is { } variable &&
                (Width(variable.Type) is not null || IsVector(variable.Type)))
            {
                return true;
            }
        }
        return false;
    }

    // The local or argument an ldloca or ldarga addresses, with its type and how it is loaded and
    // stored; an instance method's `this` is already an address, so its own address is left alone.
    private static (int Index, CliTypeIdentity Type, CilOperation Load, CilOperation Store)? Variable(
        CilMethodBody body, CilInstruction address)
    {
        switch (address)
        {
            case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }
                when (uint)local < (uint)body.LocalSignatureTypes.Length:
                return (local, body.LocalSignatureTypes[local], CilOperation.LoadLocal, CilOperation.StoreLocal);
            case { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } }:
                // A narrow argument holds what its caller passed, which its frame copy truncates (Narrow).
                return Argument(body, argument) is { } type
                    ? (argument, type, CilOperation.LoadArgument, CilOperation.StoreArgument)
                    : null;
            default:
                return null;
        }
    }

    // An argument's declared type; an instance method's `this` is already an address, so it has none here.
    private static CliTypeIdentity? Argument(CilMethodBody body, int argument)
    {
        var parameter = body.Method.IsStatic ? argument : argument - 1;
        var parameters = (body.MethodInstance?.Signature ?? body.Method.Signature).ParameterSignatureTypes;
        return (uint)parameter < (uint)parameters.Length ? parameters[parameter] : null;
    }

    // Whether the access reads or writes exactly the local's value: an indirect
    // access or initobj of a type as wide as the local's, or its primitive's
    // or enum's value field. A store of a narrow value through the address
    // truncates it, which its folded store does too (Narrow).
    private bool Accesses(CilInstruction instruction, CliTypeIdentity local)
    {
        if (IsVector(local))
        {
            // Only a view as wide as the local: a Vector2 written into a
            // Vector4's low half keeps the upper half. A System.Numerics
            // vector's lane is named by its field's token as well (the last
            // case: an indirect access names a type, a field access a field).
            return instruction.Operand switch
            {
                CilOperand.TypeIdentity { Value: var vector } =>
                    IsVector(vector) && VectorWidth(vector) == VectorWidth(local),
                CilOperand.FieldInstance { Value: var field } =>
                    instruction.Operation == CilOperation.LoadField && field.DeclaringType.Equals(local),
                _ => instruction.Operation == CilOperation.LoadField && _lanes.Lane(instruction.Operand, local) is not null,
            };
        }
        return Width(local) is { } width &&
            instruction.Operand switch
            {
                CilOperand.TypeIdentity { Value: var type } => Matches(Width(type), width, instruction.Operation),
                CilOperand.FieldInstance { Value: var field } =>
                    field.DeclaringType.Equals(local) && Matches(Width(field.FieldType), width, instruction.Operation),
                _ => false,
            };
    }

    // A load or initobj reads or clears as its type's own width and signedness. A store writes
    // its type's bytes whatever their signedness: CIL has no stind.u1 or stind.u2, so a byte's,
    // bool's or char's store through an address names i1 or i2, and its folded store converts to
    // the variable's own type (Narrow).
    private static bool Matches(string? access, string width, CilOperation operation) =>
        access == width ||
        operation is CilOperation.StoreObject or CilOperation.StoreField && access is not null && Bytes(access) == Bytes(width);

    private static string Bytes(string width) => width switch
    {
        "u1" or "i1" => "1",
        "u2" or "i2" => "2",
        _ => width,
    };

    // The primitives by how they are stored and loaded; an enum is stored as
    // its underlying type.
    internal static string? Width(CliTypeIdentity type) =>
        (type is { Shape: CliTypeShape.Named, StackStorageType: { } storage } ? storage : type) is not
        {
            Shape: CliTypeShape.Primitive,
        } primitive
            ? null
            : primitive.CanonicalName switch
            {
                "primitive:i4" or "primitive:u4" => "i4",
                "primitive:i8" or "primitive:u8" => "i8",
                "primitive:f4" => "f4",
                "primitive:f8" => "f8",
                "primitive:nativeint" or "primitive:nativeuint" => "native",
                "primitive:u1" or "primitive:bool" => "u1",
                "primitive:i1" => "i1",
                "primitive:u2" or "primitive:char" => "u2",
                "primitive:i2" => "i2",
                _ => null,
            };

    // Unsafe.As<TFrom, TTo>(ref TFrom), which returns the address it takes.
    private static bool IsAddressView(CilInstruction instruction) =>
        instruction is
        {
            Operation: CilOperation.Call,
            Operand: CilOperand.MethodInstance
            {
                Value:
                {
                    Definition: { Name: "As", GenericArity: 2, Signature.ParameterSignatureTypes: [{ Shape: CliTypeShape.ManagedByReference }] },
                    DeclaringType.FullName: "System.Runtime.CompilerServices.Unsafe",
                },
            },
        };

    private static bool IsVector(CliTypeIdentity type) => type.StackKind == CliValueKind.V128;

    private static int VectorWidth(CliTypeIdentity type) => SimdVectorStorage.Width(type);

    private static (CilOperation Operation, CilOperand Operand)? Zero(CliTypeIdentity type) =>
        IsVector(type) ? (CilOperation.DefaultValue, new CilOperand.TypeIdentity(type)) : Width(type) switch
        {
            "i4" or "u1" or "i1" or "u2" or "i2" => (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            "i8" => (CilOperation.LoadInt64, new CilOperand.ConstantI8(0)),
            "f4" => (CilOperation.LoadFloat32, new CilOperand.ConstantF4(0)),
            "f8" => (CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)),
            _ => null,
        };
}
