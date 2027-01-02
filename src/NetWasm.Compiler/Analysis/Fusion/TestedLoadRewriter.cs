// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// `held?.Dispose()` loads the object twice, tests one and calls on the other where the test passes, dropping it where it does
// not. The object is then loaded only to be tested, and again where it is used, as `if (held != null) held.Dispose()` does,
// so every use is in the block of its load.
internal sealed class TestedLoadRewriter(IBranchEntryCounter entries) : IMethodRewriteRule
{
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        IReadOnlyDictionary<int, int>? entered = null;
        Dictionary<int, int>? indices = null;
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (!IsLoad(instructions[index]) || Next(index) is not { } again || !LoadsTheSame(instructions[index], instructions[again]) ||
                Next(again) is not { } test || instructions[test].Operation != CilOperation.BranchIfTrue ||
                Next(test) is not { } dropped || instructions[dropped].Operation != CilOperation.Pop)
            {
                continue;
            }
            indices ??= Enumerable.Range(0, instructions.Length).ToDictionary(at => instructions[at].Offset);
            var used = indices[((CilOperand.BranchTarget)instructions[test].Operand).Offset];
            if (entered!.GetValueOrDefault(instructions[used].Offset) != 1 || ControlTransfers.FallsThrough(instructions[used - 1])) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            // Where another test's use starts with this load, that test's object was put in front of it and stays.
            replacements[index].Remove(instructions[index]);
            replacements[dropped].Clear();
            replacements[used].Insert(0, instructions[index]);
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        // The instruction that runs after this one, and after nothing else, past what does nothing. Something ends the method.
        int? Next(int index)
        {
            entered ??= _entries.Count(body);
            do
            {
                index++;
                if (entered.ContainsKey(instructions[index].Offset)) return null;
            }
            while (instructions[index].Operation == CilOperation.Nop);
            return index;
        }
    }

    private static bool IsLoad(CilInstruction instruction) => instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument;

    private static bool LoadsTheSame(CilInstruction first, CilInstruction second) =>
        first.Operation == second.Operation && Equals(first.Operand, second.Operand);
}
