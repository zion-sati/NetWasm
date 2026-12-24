// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

internal static class BlockFixtures
{
    internal static CilMethodBody Method(params CilInstruction[] instructions) =>
        Body(CliValueKind.Void, 8, [], instructions);

    internal static CilInstruction Jump(int offset, int target, CilOperation operation = CilOperation.Branch) =>
        I(offset, operation, new CilOperand.BranchTarget(target));

    // Each argument is one block's instructions, in offset order.
    internal static CutBlocks Cut(params CilInstruction[][] blocks)
    {
        var at = new int[blocks[^1][^1].NextOffset + 1];
        System.Array.Fill(at, -1);
        var made = ImmutableArray.CreateBuilder<BasicBlock>(blocks.Length);
        for (var index = 0; index < blocks.Length; index++)
        {
            at[blocks[index][0].Offset] = index;
            made.Add(new BasicBlock(index, blocks[index][0].Offset, [.. blocks[index]]));
        }
        return new(made.MoveToImmutable(), at);
    }

    internal static CilExceptionRegion Catch(int tryOffset, int tryLength, int handler, int length = 1) =>
        new(CilExceptionRegionKind.Catch, tryOffset, tryLength, handler, length, null, null);

    internal static CilExceptionRegion Filtered(int tryOffset, int tryLength, int filter, int handler, int length = 1) =>
        new(CilExceptionRegionKind.Filter, tryOffset, tryLength, handler, length, null, filter);
}
