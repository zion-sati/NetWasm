// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IRectangularRankFinder
{
    // The rank of a rectangular access of two or more dimensions; null for any other instruction.
    int? Find(CilInstruction instruction);
}

internal sealed class RectangularRankFinder : IRectangularRankFinder
{
    public int? Find(CilInstruction instruction) =>
        instruction is
        {
            Operation: CilOperation.LoadRectangularArrayElement or CilOperation.StoreRectangularArrayElement or
                CilOperation.LoadRectangularArrayElementAddress,
            Operand: CilOperand.TypeIdentity { Value: { Shape: CliTypeShape.Array, ArrayRank: >= 2 and var rank } },
        }
            ? rank
            : null;
}
