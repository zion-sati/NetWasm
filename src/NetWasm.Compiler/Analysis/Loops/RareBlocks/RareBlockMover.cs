// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// `Kept; again: Loads; loop { ...; if (rare) goto behind; ...; step; test } goto next; behind: block; step; if (test) goto
// again; Loads; next:`. The loads a block goes back through are what keeps the two loops apart: an engine sees one loop in
// two branches back to the same instruction, and what is alive across the call then stays in memory in all of it.
internal sealed class RareBlockMover : IRareBlockMover
{
    private static readonly (int Index, int At) Gone = (-1, 0);

    public MovedCode Move(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RareBlockLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(loops);
        List<CilInstruction>[] replacements = [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        // Where each instruction is: the replacement, and its place in that. A branch at one place goes to another.
        var places = body.Instructions.Select(static (_, index) => (Index: index, At: 0)).ToArray();
        var branches = new List<((int Index, int At) From, (int Index, int At) To)>();
        foreach (var loop in loops) Move(body, layout, loop, replacements, branches, places);
        var starts = new int[replacements.Length];
        for (var index = 1; index < starts.Length; index++) starts[index] = starts[index - 1] + replacements[index - 1].Count;
        var moved = RenumberedInstructions.Splice(body, replacements);
        var code = moved.Instructions.ToBuilder();
        foreach (var (from, to) in branches)
        {
            var branch = starts[from.Index] + from.At;
            code[branch] = code[branch] with { Operand = new CilOperand.BranchTarget(starts[to.Index] + to.At) };
        }
        return new(moved with { Instructions = code.ToImmutable() },
            [.. places.Select((place, source) => (Source: source, Place: place)).Where(static moved => moved.Place.Index >= 0)
                .Select(moved => (moved.Source, starts[moved.Place.Index] + moved.Place.At))]);
    }

    private static void Move(CilMethodBody body, MethodBranchLayout layout, RareBlockLoop moved, List<CilInstruction>[] replacements,
        List<((int Index, int At) From, (int Index, int At) To)> branches, (int Index, int At)[] places)
    {
        var (loop, code) = (moved.Loop, body.Instructions);
        for (var index = moved.Ahead; index < loop.Jump; index++) (replacements[index], places[index]) = ([], Gone);
        replacements[loop.Jump] = [.. moved.Kept.SelectMany(static load => load.Code), .. moved.Loads.SelectMany(static load => load.Code), code[loop.Jump]];
        places[loop.Jump] = (loop.Jump, replacements[loop.Jump].Count - 1);
        var again = (loop.Jump, moved.Kept.Sum(static load => load.Code.Length));
        var next = new CilInstruction(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(code[loop.End].NextOffset));
        var behind = replacements[loop.End];
        foreach (var block in moved.Blocks)
        {
            behind.Add(next);
            var place = (loop.End, behind.Count);
            // The branch over the block may leave it to be fallen into.
            for (var index = block.Start; index < block.End; index++)
            {
                (replacements[index], places[index]) = ([], index < block.Loads ? (loop.End, behind.Count + index - block.Start) : Gone);
            }
            if (Continues(code[block.Start - 1]))
            {
                replacements[block.Start] = [next];
                branches.Add(((block.Start, 0), place));
            }
            foreach (var source in layout.Sources.GetValueOrDefault(block.Start, [])) branches.Add(((source, 0), place));
            behind.AddRange(code[block.Start..block.Loads]);
            behind.AddRange(code[moved.Rest..loop.End]);
            branches.Add(((loop.End, behind.Count), again));
            behind.Add(code[loop.End]);
            behind.AddRange(moved.Loads.SelectMany(static load => load.Code));
        }
    }

    private static bool Continues(CilInstruction instruction) =>
        instruction.Operation is not (CilOperation.Branch or CilOperation.Return or CilOperation.Throw);
}
