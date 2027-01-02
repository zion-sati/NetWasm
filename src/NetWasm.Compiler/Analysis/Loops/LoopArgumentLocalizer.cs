// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopArgumentLocalizer
{
    // The body with each int argument a loop reads or writes, and each array argument a loop reads and the method only reads, in a
    // local of its own.
    CilMethodBody Rewrite(CilMethodBody body);
}

// The loop passes follow locals: a counted loop's index, its bound, the array it walks and the offsets it reads at
// are locals the loop leaves alone. An argument the method only reads is as fixed as such a local, and an inlined
// method already has its arguments in locals. So each int or array argument that a loop reads, and that the method
// neither writes nor takes the address of, is copied into a new local on entry and read from it: a loop bounded by
// `count`, walking `values` or reading at `start + index` is then the same loop whether its method was inlined or
// called. An int argument the method writes moves too, its stores with its reads, as upstream's searches count down
// `length` itself (`while (length >= 8) { length -= 8; ... }`), or a loop leaves its last index in an out parameter:
// the loop passes then see the local an inlined copy of the method has. One whose address is taken stays an argument.
internal sealed class LoopArgumentLocalizer(bool enabled) : ILoopArgumentLocalizer
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var arguments = LoopArguments(body);
        if (arguments.Length == 0) return body;
        var locals = arguments
            .Select((argument, index) => KeyValuePair.Create(argument.Argument, body.Locals.Length + index))
            .ToDictionary();
        var replacements = body.Instructions
            .Select(instruction => new List<CilInstruction>
            {
                instruction switch
                {
                    { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }
                        when locals.TryGetValue(argument, out var local) =>
                        instruction with { Operation = CilOperation.LoadLocal, Operand = new CilOperand.Index(local) },
                    { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var argument } }
                        when locals.TryGetValue(argument, out var local) =>
                        instruction with { Operation = CilOperation.StoreLocal, Operand = new CilOperand.Index(local) },
                    _ => instruction,
                },
            })
            .ToArray();
        var entry = arguments.SelectMany(argument => new[]
        {
            Synthetic(CilOperation.LoadArgument, argument.Argument),
            Synthetic(CilOperation.StoreLocal, locals[argument.Argument]),
        });
        return RenumberedInstructions.Splice(body, replacements, [.. entry]) with
        {
            MaxStack = Math.Max(1, body.MaxStack),
            Locals = body.Locals.AddRange(arguments.Select(argument => argument.Type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(arguments.Select(argument => argument.Type)),
        };
    }

    // The int arguments read or written between a backward branch and its target, which nothing takes the address of, and the array
    // arguments read there, which nothing stores to either, in order. Each instruction's place in a loop is marked once,
    // from the loops' ranges, so the work is the body's size plus the loops'.
    private static ImmutableArray<(int Argument, CliTypeIdentity Type)> LoopArguments(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        // +1 where a loop starts, -1 just past where it ends: the running sum is positive inside a loop.
        var marks = new int[instructions.Length + 1];
        var loops = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } && target <= instructions[index].Offset)
            {
                marks[indices[target]]++;
                marks[index + 1]--;
                loops = true;
            }
        }
        if (!loops) return [];
        var parameters = (body.MethodInstance?.Signature ?? body.Method.Signature).ParameterSignatureTypes;
        var first = body.Method.FirstParameterArgument;
        var addressed = instructions
            .Where(static instruction => instruction.Operation == CilOperation.LoadArgumentAddress)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToHashSet();
        var written = instructions
            .Where(static instruction => instruction.Operation == CilOperation.StoreArgument)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToHashSet();
        var used = new SortedSet<int>();
        var depth = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            depth += marks[index];
            if (depth > 0 && instructions[index] is
                { Operation: CilOperation.LoadArgument or CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var argument } })
            {
                used.Add(argument);
            }
        }
        return
        [
            .. used
                .Where(argument => argument >= first && argument - first < parameters.Length && !addressed.Contains(argument))
                .Select(argument => (argument, parameters[argument - first]))
                .Where(argument => argument.Item2.Equals(Int32) ||
                    (argument.Item2.Shape == CliTypeShape.SzArray && !written.Contains(argument.Item1))),
        ];
    }

    private static CilInstruction Synthetic(CilOperation operation, int index) =>
        new(0, 1, operation, new CilOperand.Index(index));
}
