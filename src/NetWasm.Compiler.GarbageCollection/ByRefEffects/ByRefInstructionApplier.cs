// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Only argument-backed managed-address aliases are followed. Any use that is not proved read-only is conservatively
// classified as write-and-escape.
internal sealed class ByRefInstructionApplier(
    IArgumentTypeReader arguments,
    IManagedCallEffectApplier calls) : IByRefInstructionApplier
{
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IManagedCallEffectApplier _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public ImmutableHashSet<int> Apply(AliasState state, ByRefEffectMarks marks)
    {
        var instruction = state.Instruction;
        var method = state.Request.Method;
        var stack = state.Stack;
        var producedOrigins = ImmutableHashSet<int>.Empty;
        switch (instruction.Operation)
        {
            case CilOperation.LoadArgumentAddress:
                producedOrigins = [ReadIndex(instruction)];
                break;
            case CilOperation.LoadArgument:
                {
                    var argument = ReadIndex(instruction);
                    if (_arguments.Read(method, argument).StackKind == CliValueKind.ManagedAddress)
                    {
                        producedOrigins = [argument];
                    }
                    break;
                }
            case CilOperation.LoadLocal:
                {
                    var local = ReadIndex(instruction);
                    if (method.Body.LocalSignatureTypes[local].StackKind ==
                        CliValueKind.ManagedAddress)
                    {
                        producedOrigins = state.Locals[local];
                    }
                    break;
                }
            case CilOperation.LoadFieldAddress:
            case CilOperation.LoadArrayElementAddress:
            case CilOperation.LoadRectangularArrayElementAddress:
                producedOrigins = stack[^1];
                break;
            case CilOperation.Add:
            case CilOperation.Subtract:
                if (state.Outgoing[^1] == CliValueKind.ManagedAddress)
                {
                    producedOrigins = state.Consumed
                        .Aggregate(ImmutableHashSet<int>.Empty,
                            (current, origins) => current.Union(origins));
                }
                break;
            case CilOperation.Duplicate:
                producedOrigins = stack[^1];
                break;
            case CilOperation.Call:
            case CilOperation.CallVirtual:
            case CilOperation.NewObject:
                producedOrigins = _calls.Apply(state.Request, instruction, stack, marks);
                break;
            case CilOperation.CallIndirect:
                marks.MarkUnknown(state.Consumed);
                break;
            case CilOperation.StoreObject:
            case CilOperation.CopyObject:
                marks.Write(stack[^2]);
                if (instruction.Operation == CilOperation.StoreObject)
                {
                    marks.Escape(stack[^1]);
                }
                break;
            case CilOperation.InitializeObject:
                marks.Write(stack[^1]);
                break;
            case CilOperation.CopyBlock:
            case CilOperation.InitializeBlock:
                marks.Write(stack[^3]);
                break;
            case CilOperation.StoreField:
                marks.Write(stack[^2]);
                marks.Escape(stack[^1]);
                break;
            case CilOperation.StoreStaticField:
                marks.Escape(stack[^1]);
                break;
            case CilOperation.StoreArgument:
                // `a = ref b`: what a is read for from here on may be done to b, and counts only as done to a. An address
                // from a itself, as in `a = ref Unsafe.Add(ref a, 1)`, is still a's.
                marks.MarkUnknown([stack[^1].Remove(ReadIndex(instruction))]);
                break;
            case CilOperation.StoreArrayElement:
            case CilOperation.StoreArrayElementReference:
            case CilOperation.StoreRectangularArrayElement:
                marks.Escape(stack[^1]);
                break;
            case CilOperation.CompareExchange:
                marks.MarkUnknown(state.Consumed);
                break;
            case CilOperation.Return:
                if (method.Method.Signature.ReturnType ==
                    CliValueKind.ManagedAddress && stack.Count != 0)
                {
                    marks.Return(stack[^1]);
                }
                break;
            default:
                if (!IsProvedReadOnlyConsumer(instruction.Operation))
                {
                    marks.MarkUnknown(state.Consumed);
                }
                break;
        }
        return producedOrigins;
    }

    private static int ReadIndex(CilInstruction instruction) =>
        ((CilOperand.Index)instruction.Operand).Value;

    private static bool IsProvedReadOnlyConsumer(CilOperation operation) =>
        operation is CilOperation.Nop or CilOperation.Pop or
            CilOperation.LoadObject or CilOperation.LoadField or
            CilOperation.LoadFieldAddress or CilOperation.LoadArrayElementAddress or
            CilOperation.LoadRectangularArrayElementAddress or
            CilOperation.Add or CilOperation.Subtract or
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
            CilOperation.CompareGreaterThanUnsigned or
            CilOperation.CompareLessThanSigned or
            CilOperation.CompareLessThanUnsigned or
            CilOperation.Branch or CilOperation.BranchIfTrue or
            CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or
            CilOperation.BranchIfNotEqual or
            CilOperation.BranchIfGreaterThanSigned or
            CilOperation.BranchIfGreaterThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanSigned or
            CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfLessThanOrEqualUnsigned or
            CilOperation.StoreLocal or CilOperation.Readonly or
            CilOperation.Volatile or CilOperation.Unaligned or
            CilOperation.Constrained or CilOperation.Leave or
            CilOperation.EndFinally or CilOperation.EndFilter or
            CilOperation.Throw or CilOperation.Rethrow;
}
