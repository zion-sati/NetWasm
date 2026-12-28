// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Each path ends with a load of a local that holds new objects of the class alone, then goes there by a br or runs into it.
// No other path comes in after the load, so what they bring is what they load.
internal sealed class MetObjectFinder(
    INonFallthroughEntryFinder entries,
    INewObjectLocalFinder objects) : IMetObjectFinder
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly INewObjectLocalFinder _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public ImmutableArray<MetObject> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!BranchesWithALoad(instructions)) return [];
        var entered = _entries.Find(body);
        var branches = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operand is CilOperand.BranchTarget)
            .ToLookup(index => ((CilOperand.BranchTarget)instructions[index].Operand).Offset);
        IReadOnlyDictionary<int, CliTypeIdentity>? classes = null;
        var met = ImmutableArray.CreateBuilder<MetObject>();
        for (var join = 1; join < instructions.Length; join++)
        {
            var sources = branches[instructions[join].Offset];
            if (!sources.Any() || sources.Any(source => instructions[source].Operation != CilOperation.Branch)) continue;
            var ends = sources.Select(source => entered.Contains(instructions[source].Offset) ? null : LoadBefore(instructions, entered, source));
            if (Previous(instructions, entered, join) is not { } previous || ControlTransfers.FallsThrough(instructions[previous]))
            {
                ends = ends.Append(LoadBefore(instructions, entered, join));
            }

            if (ends.ToArray() is not { Length: > 1 } loads || loads.Contains(null)) continue;
            classes ??= _objects.Find(body);
            var made = loads.Select(load => classes.GetValueOrDefault(((CilOperand.Index)instructions[load!.Value].Operand).Value)).Distinct().ToArray();
            if (made is [{ } only]) met.Add(new(join, only, [.. loads.Select(static load => load!.Value)]));
        }

        return met.ToImmutable();
    }

    // Asked first, as most bodies have none: at least one of the paths that meet ends with a branch.
    private static bool BranchesWithALoad(ImmutableArray<CilInstruction> instructions)
    {
        var last = CilOperation.Nop;
        foreach (var instruction in instructions)
        {
            if (instruction.Operation == CilOperation.Branch && last == CilOperation.LoadLocal) return true;
            if (instruction.Operation != CilOperation.Nop) last = instruction.Operation;
        }

        return false;
    }

    private static int? LoadBefore(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int index) =>
        Previous(instructions, entered, index) is { } previous && instructions[previous].Operation == CilOperation.LoadLocal ? previous : null;

    // The instruction that runs right before, past nops that no other path comes to, or null.
    private static int? Previous(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int index)
    {
        for (var previous = index - 1; previous >= 0; previous--)
        {
            if (instructions[previous].Operation != CilOperation.Nop) return previous;
            if (entered.Contains(instructions[previous].Offset)) return null;
        }

        return null;
    }
}
