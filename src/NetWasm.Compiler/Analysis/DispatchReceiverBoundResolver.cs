// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal interface IDispatchReceiverBoundResolver
{
    CliTypeIdentity? Resolve(ReachabilityInstructionRequest request, int callIndex, MethodInstanceModel declaration);
}

// The static type every receiver of a call is assignable to, where the runtime guarantees it: a non-virtual call that
// dispatches on its receiver's exact type (a struct's base.Equals) reaches only the type the receiver was boxed from,
// where a box pushed it and each argument after it is one plain load. A virtual call has none: the declared type of what
// pushes its receiver only claims what the reference is, and code that re-types memory (Unsafe.As, an offset address, a
// copy of a reference's bits) can put another type's object behind it, whose own override desktop .NET then calls.
// Receiver flow follows those objects to the call (RECEIVER_TYPE_FLOW_DESIGN.md, 11.5).
internal sealed class DispatchReceiverBoundResolver(
    ITypeOperandResolver typeOperands,
    INullableTypeResolver nullableTypes) : IDispatchReceiverBoundResolver
{
    public CliTypeIdentity? Resolve(ReachabilityInstructionRequest request, int callIndex, MethodInstanceModel declaration)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(declaration);
        // A call at the first instruction has no box before it: its producer index is negative.
        return request.Body.Instructions[callIndex].Operation == CilOperation.Call
            ? BoxedReceiver(request, callIndex, declaration)
            : null;
    }

    private CliTypeIdentity? BoxedReceiver(ReachabilityInstructionRequest request, int callIndex, MethodInstanceModel declaration)
    {
        var instructions = request.Body.Instructions;
        var producer = callIndex - 1 - declaration.Signature.ParameterSignatureTypes.Length;
        if (producer < 0 || instructions[producer].Operation != CilOperation.Box)
        {
            return null;
        }
        for (var index = producer + 1; index <= callIndex; index++)
        {
            if (index < callIndex && instructions[index].Operation is not (
                    CilOperation.LoadArgument or CilOperation.LoadLocal or CilOperation.LoadNull or CilOperation.LoadString) ||
                IsEntered(request.Body, instructions[index].Offset))
            {
                return null;
            }
        }
        // Boxing Nullable<T> pushes a boxed T or null, never a Nullable<T>.
        var boxed = typeOperands.Resolve(instructions[producer], request.Method);
        return boxed is { IsValueType: true, ContainsGenericParameters: false } && nullableTypes.Resolve(boxed) is null
            ? boxed
            : null;
    }

    private static bool IsEntered(CilMethodBody body, int offset) =>
        body.Instructions.Any(instruction => instruction.Operand is CilOperand.BranchTarget target && target.Offset == offset) ||
        body.ExceptionRegions.Any(region => region.HandlerOffset == offset || region.FilterOffset == offset);
}
