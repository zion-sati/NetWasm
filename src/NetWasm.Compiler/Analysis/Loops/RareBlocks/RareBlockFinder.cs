// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// A block that calls and then reads fields of a struct again, which the call may have changed, and that the code ahead of the
// loop reads the same way. What an iteration still does after it is the loop's step and test, which are done ahead of the
// loads once the block is behind the loop.
internal sealed class RareBlockFinder(
    ILocalFieldLoadReader loads,
    IEqualityComparer<LocalFieldLoad> comparer,
    ISkippableLoopInstructionFinder skippable,
    ILoopTailReader tails) : IRareBlockFinder
{
    private readonly ILocalFieldLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly IEqualityComparer<LocalFieldLoad> _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
    private readonly ISkippableLoopInstructionFinder _skippable = skippable ?? throw new ArgumentNullException(nameof(skippable));
    private readonly ILoopTailReader _tails = tails ?? throw new ArgumentNullException(nameof(tails));

    public RareBlockLoop? Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(handlers);
        // The mover puts the loads in the jump's place, so a path that lands on the jump would make them too.
        if (IsLandedOn(layout, loop.Jump)) return null;
        var ahead = _loads.Read(layout, loop.Jump);
        if (ahead.IsEmpty) return null;
        var skipped = _skippable.Find(layout, handlers, loop);
        var blocks = ImmutableArray.CreateBuilder<RareBlock>();
        (int Next, ImmutableArray<LocalFieldLoad> Loads)? shared = null;
        for (var index = loop.Jump + 1; index < loop.End; index++)
        {
            if (Ending(layout, index) is not { } rest || Block(layout, index, ahead) is not { } ended ||
                !skipped[ended.Block.Start - loop.Jump - 1])
            {
                continue;
            }
            var (block, loads) = ended;
            // They go back to the loop through the same loads.
            if (shared is var (sharedRest, sharedLoads) && (sharedRest != rest || !AreTheSame(sharedLoads, loads))) return null;
            shared ??= (rest, loads);
            blocks.Add(block);
        }
        return shared is var (next, again) && _tails.CanRunAheadOf(layout, loop, next, again)
            ? new(loop, loop.Jump - ahead.Sum(static load => load.Code.Length), [.. ahead.Where(load => !again.Contains(load, _comparer))], again,
                blocks.ToImmutable(), next)
            : null;
    }

    // Where the iteration goes on from a block whose last instruction but for a branch is the one ahead of index.
    private static int? Ending(MethodBranchLayout layout, int index) =>
        layout.Instructions[index].Operation == CilOperation.Branch ? layout.Targets[index]
        : IsLandedOn(layout, index) ? index
        : null;

    private (RareBlock Block, ImmutableArray<LocalFieldLoad> Loads)? Block(MethodBranchLayout layout, int end, ImmutableArray<LocalFieldLoad> ahead)
    {
        var loads = _loads.Read(layout, end);
        var known = loads.Length;
        while (known > 0 && ahead.Contains(loads[known - 1], _comparer)) known--;
        loads = loads[known..];
        if (loads.IsEmpty) return null;
        var first = end - loads.Sum(static load => load.Code.Length);
        var start = first;
        var calls = false;
        while (!IsLandedOn(layout, start) && FallsThrough(layout.Instructions[start - 1]))
        {
            start--;
            calls |= layout.Instructions[start].Operation == CilOperation.Call;
        }
        // The branch the block ends with stays where another path goes on through it.
        var past = layout.Instructions[end].Operation == CilOperation.Branch && !IsLandedOn(layout, end) ? end + 1 : end;
        return calls ? (new(start, first, past), loads) : null;
    }

    private static bool FallsThrough(CilInstruction instruction) => instruction.Operand is not CilOperand.BranchTarget &&
        instruction.Operation is not (CilOperation.Return or CilOperation.Throw);

    private bool AreTheSame(ImmutableArray<LocalFieldLoad> first, ImmutableArray<LocalFieldLoad> second) =>
        first.Length == second.Length && first.All(load => second.Contains(load, _comparer));

    private static bool IsLandedOn(MethodBranchLayout layout, int index) => layout.Landings.Contains(layout.Instructions[index].Offset);
}
