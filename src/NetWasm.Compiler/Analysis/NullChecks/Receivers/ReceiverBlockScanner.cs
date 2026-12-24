// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal sealed class ReceiverBlockScanner(
    IEntryOriginMerger entries,
    IReceiverDepthReader depths,
    IOriginTransfer transfer) : IReceiverBlockScanner
{
    private readonly IEntryOriginMerger _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IReceiverDepthReader _depths = depths ?? throw new ArgumentNullException(nameof(depths));
    private readonly IOriginTransfer _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));

    public void Scan(ValidatedControlFlowGraph controlFlow, BasicBlock block, ReceiverScan scan)
    {
        var state = new BlockOrigins(_entries.Merge(controlFlow, block, scan.Exits), [], block.Index);
        var origins = state.Stack;
        foreach (var instruction in block.Instructions)
        {
            if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
            {
                origins.Clear();
                continue;
            }
            if (origins.Count != stack.Length)
            {
                origins.Clear();
                origins.AddRange(Enumerable.Repeat(ReceiverOrigin.Unknown, stack.Length));
            }
            if (_depths.Read(instruction) is > 0 and var depth && stack[^depth] == CliValueKind.ManagedReference)
            {
                switch (origins[^depth])
                {
                    case { Kind: ReceiverOriginKind.Constructed }:
                    case { Kind: ReceiverOriginKind.This } when scan.Slots.ThisHolds:
                        scan.Proven.Add(instruction.Offset);
                        break;
                    case { Kind: ReceiverOriginKind.Loaded, Slot: var slot, Block: var loadedIn }:
                        scan.Unproven.Add(new(loadedIn, instruction.Offset, slot));
                        break;
                }
            }
            // A branch takes its operands off the top; what lies beneath them is what its targets start with.
            if (instruction.Offset == block.Terminator.Offset && BranchPops(instruction) is { } taken && origins.Count >= taken)
            {
                scan.Exits[block.Index] = origins.GetRange(0, origins.Count - taken);
            }
            _transfer.Apply(instruction, state, scan.Slots, scan.ConstructedStores);
        }
        scan.Exits.TryAdd(block.Index, origins);
    }

    // How many values a branch pops; the stack-effect table follows only the one-operand
    // conditional branches, as a branch ends what a straight run of instructions can say.
    private static int? BranchPops(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Branch => 0,
        CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => 1,
        CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
            CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfLessThanOrEqualUnsigned => 2,
        _ => null,
    };
}
