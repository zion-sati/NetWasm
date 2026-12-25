// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.DeadValues;

// Marks backward from what later code can see, as LLVM's dead code elimination does. The roots:
// - an instruction the body's effect classifier does not call None: a call (but one to a method the body's
//   EffectFreeCallees names), a store outside the locals and arguments, a read that may throw, a static field read
//   (whether its class constructor ran first is not this pass's question);
// - a branch, return, throw, rethrow, leave, endfinally or endfilter, whatever the classifier says, and a nop, so the
//   body's control flow and shape stay;
// - a store to a local or argument whose address the body takes, which a ref may read anywhere, and a store to a pinned
//   local, which keeps what it holds alive and in place;
// - every instruction no path reaches, which this pass does not judge;
// - both ends of a value that meets another at a join, and every instruction that starts with a value of no known
//   producer: past such a join a value's uses are not followed (StackValueOrigins), so neither end may go. A value that
//   only crosses block boundaries has all its uses known, and lies at one depth on every path, so it may.
// A live instruction makes the instructions that pushed its operands live. A live load (or address) of a local or
// argument makes live every store to it that some path reads before the next store (ICilSlotLivenessAnalyzer), whatever
// the path: a store no path reads goes, and one a path reads stays while any load of the slot does. A live dup makes both
// its consumers live, so no copy is left on the stack unread. A live reader of a value makes its readers on other paths
// live, and a value that meets another at a join does the same, so each path takes the value off the stack. A pop that
// alone reads a value stays exactly when what it drops stays. A live instruction whose value only instructions that go
// would read is followed by a pop. Each instruction is marked once, each producer-consumer edge followed twice at most
// and each slot's stores taken once, so the pass is linear in the body's instructions times its stack depth, as the
// origins it reads are. Bodies with protected regions are not supported: the liveness it reads does not follow them.
internal sealed class LiveInstructionMarker(IInstructionEffectClassifierFactory effects, ISlotAccessReader slots, ICilSlotLivenessAnalyzer liveness) : ILiveInstructionMarker
{
    private readonly IInstructionEffectClassifierFactory _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));

    public LiveInstructions? Mark(ValidatedControlFlowGraph validated, StackValueOrigins origins)
    {
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(origins);
        var graph = validated.Graph;
        var body = graph.MethodBody;
        var instructions = body.Instructions;
        var effects = _effects.For(validated);
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices.Add(instructions[index].Offset, index);
        var accesses = new SlotAccess?[instructions.Length];
        var stores = new Dictionary<Slot, List<int>>();
        var addressed = new HashSet<Slot>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (_slots.Read(instructions[index]) is not { } access) continue;
            accesses[index] = access;
            if (access.Kind == SlotAccessKind.Address) addressed.Add(access.Slot);
            if (access.Kind != SlotAccessKind.Store) continue;
            if (!stores.TryGetValue(access.Slot, out var list)) stores.Add(access.Slot, list = []);
            list.Add(index);
        }
        var live = new bool[instructions.Length];
        Array.Fill(live, true);
        foreach (var block in graph.Blocks)
        {
            if (!graph.ReachableBlocks.Contains(block.Index)) continue;
            var start = indices[block.Instructions[0].Offset];
            foreach (var instruction in block.Instructions)
            {
                var index = indices[instruction.Offset];
                live[index] = Root(effects, body, validated.InstructionEntryStacks, index, start, accesses[index], addressed, origins);
            }
        }
        var operands = new List<int>?[instructions.Length];
        foreach (var (producer, consumers) in origins.Consumers)
        {
            foreach (var consumer in consumers)
            {
                (operands[consumer] ??= []).Add(producer);
            }
        }
        var liveness = _liveness.Analyze(instructions, indices, stores.Keys);
        var read = new bool[instructions.Length];
        var work = new Stack<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (live[index]) work.Push(index);
        }
        while (work.Count > 0)
        {
            var index = work.Pop();
            foreach (var producer in operands[index] ?? [])
            {
                Push(producer);
                if (read[producer]) continue;
                read[producer] = true;
                PushReaders(producer);
            }
            if (accesses[index] is { Kind: SlotAccessKind.Load or SlotAccessKind.Address, Slot: var loaded } &&
                stores.Remove(loaded, out var written))
            {
                foreach (var store in written)
                {
                    if (liveness.IsLive(loaded, store + 1)) Push(store);
                }
            }
            if (instructions[index].Operation == CilOperation.Duplicate || origins.Escaped.Contains(index)) PushReaders(index);
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            if (!live[index] && instructions[index].Operation == CilOperation.Pop && operands[index] is { Count: > 0 } dropped &&
                dropped.All(producer => live[producer] && origins.Consumers[producer].Count == 1))
            {
                live[index] = true;
            }
        }
        var popAfter = new bool[instructions.Length];
        var removed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            removed |= !live[index];
            popAfter[index] = live[index] && instructions[index].Operation != CilOperation.Duplicate &&
                origins.ConsumersOf(index) is { Count: > 0 } readers && readers.All(reader => !live[reader]);
        }
        return removed ? new LiveInstructions([.. live], [.. popAfter]) : null;

        void PushReaders(int producer)
        {
            foreach (var reader in origins.Consumers.GetValueOrDefault(producer, [])) Push(reader);
        }

        void Push(int index)
        {
            if (live[index]) return;
            live[index] = true;
            work.Push(index);
        }
    }

    private static bool Root(IInstructionEffectClassifier effects, CilMethodBody body, StackDictionary stacks, int index,
        int blockStart, SlotAccess? access, HashSet<Slot> addressed, StackValueOrigins origins) =>
        effects.Classify(body.Instructions, stacks, index, blockStart) != InstructionEffect.None ||
        body.Instructions[index].Operation is CilOperation.Nop or CilOperation.Return or CilOperation.Throw or
            CilOperation.Rethrow or CilOperation.Leave or CilOperation.EndFinally or CilOperation.EndFilter or
            CilOperation.Branch or CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or
            CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned or
            CilOperation.Switch ||
        access is { Kind: SlotAccessKind.Store, Slot: var stored } &&
            (addressed.Contains(stored) || !stored.IsArgument && body.PinnedLocals.Contains(stored.Index)) ||
        origins.Escaped.Contains(index) ||
        origins.Producers[index].Any(static producer => producer < 0);
}
