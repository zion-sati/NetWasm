// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

// 0: if (arg) goto 3; 2: goto 0; 3: if (arg) goto 6; 5: goto 0; 6: nop, return; as a dispatcher of all but the last block.
internal static class LoopWithExits
{
    private static readonly int[] LoopOffsets = [0, 2, 3, 5];

    public static ValidatedControlFlowGraph Graph { get; } = Validate(Body(CliValueKind.Void, 1, [],
        I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
        I(2, CilOperation.Branch, new CilOperand.BranchTarget(0)),
        I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(4, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
        I(5, CilOperation.Branch, new CilOperand.BranchTarget(0)),
        I(6, CilOperation.Nop),
        I(7, CilOperation.Return)));

    public static IEnumerable<int> Loop => LoopOffsets.Select(At);

    public static int At(int offset) => Graph.Graph.GetBlockAtOffset(offset).Index;

    public static StructuredBlockDraft Block(int offset) => new(Graph.Graph.GetBlockAtOffset(offset));

    public static StructuredDispatcherDraft Dispatcher(int? entry, params StructuredRegionDraft[] exit) => new(
        entry is int offset ? At(offset) : null,
        [.. LoopOffsets.Select(start => new StructuredDispatcherBlockDraft(Block(start).Block, null, null))],
        [new(At(6), new([.. exit]))]);
}
