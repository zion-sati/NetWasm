// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface ICountedElementAccessFinder
{
    // The element accesses of a body at an int local plus a constant, of an array a local or argument holds, in order.
    ImmutableArray<CountedElementAccess> Find(ValidatedControlFlowGraph controlFlow, StackValueOrigins values);
}

// An element access at Access (ldelem, ldelema or stelem) of the array ArrayLoad loads from a local or argument, at the
// index the load of Counter at CounterLoad plus Offset pushes, the last instruction of which is IndexEnd; Element is the
// type the slot's declared array type holds. The array's load, the index and the access lie in one block, in that order,
// and the access is the only instruction that takes the index.
internal sealed record CountedElementAccess(
    int Access, int ArrayLoad, int CounterLoad, int IndexEnd, int Counter, int Offset, CliTypeIdentity Element);

// Reads each element access's operands back through the values they take (StackValueOrigins): the array, a local's or an
// argument's, loaded in the access's block; the index, the load of an int local alone, or that load and a constant
// added or subtracted (`a[i]`, `a[i + 1]`, `a[i - 1]`, `a[1 + i]`), with no checked arithmetic. An offset whose
// size passes MaximumOffset is left out, so a test of the counter's range plus it never passes a long. The array's
// declared type must be an array of a closed element type other than a pointer, the type a mark of its index takes.
internal sealed class CountedElementAccessFinder : ICountedElementAccessFinder
{
    internal const int MaximumOffset = 1 << 24;

    public ImmutableArray<CountedElementAccess> Find(ValidatedControlFlowGraph controlFlow, StackValueOrigins values)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(values);
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var blockOf = new int[instructions.Length];
        foreach (var block in graph.Blocks) Array.Fill(blockOf, block.Index, indices[block.StartOffset], block.Instructions.Length);
        var found = ImmutableArray.CreateBuilder<CountedElementAccess>();
        for (var access = 0; access < instructions.Length; access++)
        {
            var consumed = instructions[access].Operation switch
            {
                CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or
                    CilOperation.LoadArrayElementAddress => 2,
                CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => 3,
                _ => 0,
            };
            if (consumed == 0 ||
                !controlFlow.InstructionEntryStacks.TryGetValue(instructions[access].Offset, out var stack) ||
                values.Producer(access, stack.Length - consumed) is not { } arrayLoad ||
                Element(body, instructions[arrayLoad]) is not { } element ||
                values.SoleProducer(access, stack.Length - consumed + 1) is not { } indexEnd ||
                Index(instructions, values, controlFlow, indexEnd) is not var (counterLoad, counter, offset) ||
                !(arrayLoad < counterLoad && counterLoad <= indexEnd && indexEnd < access) ||
                blockOf[arrayLoad] != blockOf[access] || blockOf[counterLoad] != blockOf[access] ||
                body.Locals[counter] != CliValueKind.I4)
            {
                continue;
            }
            found.Add(new CountedElementAccess(access, arrayLoad, counterLoad, indexEnd, counter, offset, element));
        }
        return found.ToImmutable();
    }

    // The counter's load, its local and the constant the index adds to it.
    private static (int Load, int Counter, int Offset)? Index(
        ImmutableArray<CilInstruction> instructions, StackValueOrigins values, ValidatedControlFlowGraph controlFlow, int end)
    {
        if (Counter(instructions[end]) is { } alone) return (end, alone, 0);
        var operation = instructions[end].Operation;
        if (operation is not (CilOperation.Add or CilOperation.Subtract) ||
            !controlFlow.InstructionEntryStacks.TryGetValue(instructions[end].Offset, out var stack) ||
            values.SoleProducer(end, stack.Length - 2) is not { } left ||
            values.SoleProducer(end, stack.Length - 1) is not { } right)
        {
            return null;
        }
        if (Counter(instructions[left]) is { } counter && Constant(instructions[right]) is { } constant)
        {
            return (left, counter, operation == CilOperation.Add ? constant : -constant);
        }
        // `k + i`: a constant subtracted from is no index of the counter's.
        return operation == CilOperation.Add && Constant(instructions[left]) is { } addend &&
            Counter(instructions[right]) is { } added
                ? (right, added, addend)
                : null;
    }

    private static int? Counter(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ? local : null;

    private static int? Constant(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= -MaximumOffset and <= MaximumOffset and var value } }
            ? value
            : null;

    // The element type of the array a local or argument's declared type holds, where the access's array is loaded from one.
    private static CliTypeIdentity? Element(CilMethodBody body, CilInstruction load)
    {
        CliTypeIdentity? type = load switch
        {
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } =>
                local < body.LocalSignatureTypes.Length ? body.LocalSignatureTypes[local] : null,
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } =>
                Parameter(body, argument),
            _ => null,
        };
        while (type is { Shape: CliTypeShape.Modified, ElementType: { } unmodified }) type = unmodified;
        return type is
        {
            Shape: CliTypeShape.SzArray,
            ElementType:
            {
                ContainsGenericParameters: false,
                Shape: not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer),
            } element,
        }
            ? element
            : null;
    }

    // An argument's declared type. An instance method's argument 0 is its receiver, whose type is the owner's: once
    // Unsafe.As<T[]>(this) is lowered the receiver can be an access's array, and it is none the signature declares.
    private static CliTypeIdentity? Parameter(CilMethodBody body, int argument) =>
        body.MethodInstance is { } method &&
        argument - (method.Definition.IsStatic ? 0 : 1) is var parameter &&
        (uint)parameter < (uint)method.Signature.ParameterSignatureTypes.Length
            ? method.Signature.ParameterSignatureTypes[parameter]
            : null;
}
