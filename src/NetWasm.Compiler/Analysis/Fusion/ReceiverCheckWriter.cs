// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A callvirt of a method that is not virtual, or is final, only checks its receiver, once the arguments are made. A body that
// doesn't touch the receiver first, as an iterator's maker, which only keeps it, would lose that check when it is inlined. So
// the arguments and the receiver go to locals, a null receiver throws null, which is a NullReferenceException, and the call
// needs no check of its own. What is proven not null loses the check again like any other test.
internal sealed class ReceiverCheckWriter(ICalledMethodResolver calledMethods) : IReceiverCheckWriter
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public CheckedCalls Write(CilMethodBody body, ImmutableHashSet<int> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(calls);
        var instructions = body.Instructions;
        if (!instructions.Any(instruction => instruction.Operation == CilOperation.CallVirtual && calls.Contains(instruction.Offset)))
        {
            return new(body, calls);
        }
        var types = new List<CliTypeIdentity>();
        var replacements = new List<CilInstruction>[instructions.Length];
        var moved = ImmutableHashSet.CreateBuilder<int>();
        var count = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            var called = calls.Contains(instructions[index].Offset);
            replacements[index] = called && instructions[index].Operation == CilOperation.CallVirtual
                ? Checked(instructions[index], body.Locals.Length + types.Count, types)
                : [instructions[index]];
            count += replacements[index].Count;
            // The call is the last of what replaces it.
            if (called) moved.Add(count - 1);
        }
        return new(
            RenumberedInstructions.Splice(body, replacements) with
            {
                Locals = body.Locals.AddRange(types.Select(static type => type.StackKind)),
                LocalSignatureTypes = body.LocalSignatureTypes.AddRange(types),
            },
            moved.ToImmutable());
    }

    private List<CilInstruction> Checked(CilInstruction call, int receiver, List<CliTypeIdentity> types)
    {
        var method = _calledMethods.Resolve(call)!;
        types.Add(method.DeclaringType);
        types.AddRange(method.Signature.ParameterSignatureTypes);
        var arguments = Enumerable.Range(receiver + 1, method.Signature.ParameterSignatureTypes.Length).ToArray();
        List<CilInstruction> written =
        [
            .. arguments.Reverse().Select(argument => Access(CilOperation.StoreLocal, argument)),
            Access(CilOperation.StoreLocal, receiver),
            Access(CilOperation.LoadLocal, receiver),
        ];
        written.AddRange(
        [
            // Past the two instructions that throw.
            Written(CilOperation.BranchIfTrue, RenumberedInstructions.Local(written.Count + 3)),
            Written(CilOperation.LoadNull, new CilOperand.None()),
            Written(CilOperation.Throw, new CilOperand.None()),
            Access(CilOperation.LoadLocal, receiver),
            .. arguments.Select(argument => Access(CilOperation.LoadLocal, argument)),
            call with { Operation = CilOperation.Call },
        ]);
        return written;

        CilInstruction Access(CilOperation operation, int local) => Written(operation, new CilOperand.Index(local));

        CilInstruction Written(CilOperation operation, CilOperand operand) => call with { Operation = operation, Operand = operand };
    }
}
