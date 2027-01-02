// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

// The variables the flow does not follow, the locals and after them the arguments, and the arguments no caller passes null
// that stay what the caller passed.
internal sealed record NonNullSlots(HashSet<int> Unfollowed, HashSet<int> NonNullArguments);

// One method body being solved.
internal sealed record NonNullBody(
    ManagedMethodBody Method,
    IReadOnlyDictionary<string, DispatchCallSiteModel> Sites,
    BlockLocalValues<ImmutableHashSet<string>?> Values,
    NonNullSlots Slots)
{
    // The local or argument the instruction names, as the flow numbers it.
    public int Variable(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value +
        (instruction.Operation is CilOperation.LoadArgument or CilOperation.StoreArgument ? Method.ControlFlow.Graph.MethodBody.Locals.Length : 0);

    // How many values the stack holds where the block starts.
    public int Height(BasicBlock block) => Method.ControlFlow.InstructionEntryStacks[block.Instructions[0].Offset].Length;
}

// What reading a block once says: what reaches its successors, and what reaches the one successor where a tested value
// is not null instead (-1: none); what its ret returns, where it returns; and the references it stores into fields.
internal sealed record NonNullBlockOutcome(
    NonNullBlockEntry? Exit,
    NonNullBlockEntry? TestedExit,
    int TestedSuccessor,
    bool Returns,
    ImmutableHashSet<string>? Returned,
    List<NonNullFieldStore> FieldStores)
{
    // Whether the block ends with a null test of a reference that is not null whatever any method returns.
    public bool ProvenTest { get; init; }

    // The offsets of the block's callvirts, reads of a type and new delegates on such a reference, or null where it has none.
    public List<int>? ProvenReceivers { get; init; }
}
