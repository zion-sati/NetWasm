// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

internal interface ICilSlotLiveness
{
    // Whether some path from the instruction at index reads the local or argument before writing it.
    bool IsLive(Slot slot, int index);
}

// Whether a local or argument is live where an instruction starts: some path from it reads it (or takes its address)
// before writing it. Each one of the set spreads backward from its reads over the blocks it is live through, stopping
// at blocks that write it, so the work is the size of their live ranges rather than the body times their number, and a
// pass that asks about many loops in one method pays for one analysis. ldloc, ldloca, ldarg and ldarga read and stloc
// and starg write; the decoder rejects jmp and arglist, the only other readers of arguments. Bodies with switches or protected regions
// are not supported: their callers leave such bodies alone. A query finds the slot's next access in its block by search
// over the positions of the slot's accesses, so its cost does not grow with how far that access is: a block of tens of
// thousands of locals each stored far ahead of its read costs a search per query rather than a walk across the block.
internal sealed class CilSlotLiveness : ICilSlotLiveness
{
    private readonly ImmutableArray<CilInstruction> _instructions;
    private readonly int[] _blockOf;
    private readonly int[] _blockEnds;
    // The blocks each local or argument is live at the end of.
    private readonly Dictionary<Slot, HashSet<int>> _liveOut;

    // The instructions that read or write each local or argument, in order.
    private readonly Dictionary<Slot, List<int>> _accesses;

    private CilSlotLiveness(
        ImmutableArray<CilInstruction> instructions, int[] blockOf, int[] blockEnds, Dictionary<Slot, HashSet<int>> liveOut,
        Dictionary<Slot, List<int>> accesses)
    {
        _instructions = instructions;
        _blockOf = blockOf;
        _blockEnds = blockEnds;
        _liveOut = liveOut;
        _accesses = accesses;
    }

    public static CilSlotLiveness Compute(
        ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, IEnumerable<Slot> slots)
    {
        ArgumentNullException.ThrowIfNull(indices);
        ArgumentNullException.ThrowIfNull(slots);
        var tracked = slots.ToHashSet();

        // Blocks: a leader at the start, at each branch target and after each branch or exit.
        var leaders = new bool[instructions.Length + 1];
        leaders[0] = true;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target }) leaders[indices[target]] = true;
            if (instructions[index].Operand is CilOperand.BranchTarget || Ends(instructions[index].Operation)) leaders[index + 1] = true;
        }
        var starts = Enumerable.Range(0, instructions.Length).Where(index => leaders[index]).ToArray();
        var blockOf = new int[instructions.Length];
        var blockEnds = new int[starts.Length];
        for (var block = 0; block < starts.Length; block++)
        {
            blockEnds[block] = block + 1 < starts.Length ? starts[block + 1] : instructions.Length;
            for (var index = starts[block]; index < blockEnds[block]; index++) blockOf[index] = block;
        }
        var predecessors = Enumerable.Range(0, starts.Length).Select(static _ => new List<int>()).ToArray();
        for (var block = 0; block < starts.Length; block++)
        {
            var last = instructions[blockEnds[block] - 1];
            if (last.Operand is CilOperand.BranchTarget { Offset: var target }) predecessors[blockOf[indices[target]]].Add(block);
            if (last.Operation != CilOperation.Branch && last.Operation != CilOperation.Leave && !Ends(last.Operation) &&
                blockEnds[block] < instructions.Length)
            {
                predecessors[block + 1].Add(block);
            }
        }

        // Each tracked slot's accesses, its reads and writes, and the blocks that write it.
        var accesses = tracked.ToDictionary(static slot => slot, static _ => new List<int>());
        var reads = tracked.ToDictionary(static slot => slot, static _ => new List<int>());
        var writes = tracked.ToDictionary(static slot => slot, static _ => new List<int>());
        var writers = tracked.ToDictionary(static slot => slot, static _ => new HashSet<int>());
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Access(instructions[index]) is not var (slot, write) || !tracked.Contains(slot)) continue;
            accesses[slot].Add(index);
            if (write)
            {
                writers[slot].Add(blockOf[index]);
                writes[slot].Add(index);
            }
            else
            {
                reads[slot].Add(index);
            }
        }

        var liveOut = new Dictionary<Slot, HashSet<int>>();
        foreach (var slot in tracked)
        {
            var blocks = new HashSet<int>();
            var pending = new Stack<int>();
            void Enter(int block)
            {
                foreach (var predecessor in predecessors[block])
                {
                    if (blocks.Add(predecessor)) pending.Push(predecessor);
                }
            }
            // A read the block does not write the slot before makes it live where the block starts.
            foreach (var read in reads[slot])
            {
                var block = blockOf[read];
                var next = NextAt(writes[slot], starts[block]);
                if (next >= writes[slot].Count || writes[slot][next] >= read) Enter(block);
            }
            // Live at a block's end and not written in it: live where it starts too.
            while (pending.TryPop(out var block))
            {
                if (!writers[slot].Contains(block)) Enter(block);
            }
            liveOut[slot] = blocks;
        }
        return new(instructions, blockOf, blockEnds, liveOut, accesses);
    }

    // Whether some path from the instruction at index reads the slot before writing it; a slot outside the set the
    // analysis was computed for is an error.
    public bool IsLive(Slot slot, int index)
    {
        var live = _liveOut[slot];
        if (index >= _instructions.Length) return false;
        var block = _blockOf[index];
        var accesses = _accesses[slot];
        var next = NextAt(accesses, index);
        if (next < accesses.Count && accesses[next] < _blockEnds[block]) return !Access(_instructions[accesses[next]])!.Value.Write;
        return live.Contains(block);
    }

    // Where in the positions the first one at or after the index is, which is their count when none is.
    private static int NextAt(List<int> positions, int index)
    {
        var found = positions.BinarySearch(index);
        return found >= 0 ? found : ~found;
    }

    private static (Slot Slot, bool Write)? Access(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } =>
            ((false, local), false),
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } => ((false, local), true),
        { Operation: CilOperation.LoadArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } } =>
            ((true, argument), false),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var argument } } => ((true, argument), true),
        _ => null,
    };

    private static bool Ends(CilOperation operation) =>
        operation is CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or
            CilOperation.Branch or CilOperation.Leave;
}
