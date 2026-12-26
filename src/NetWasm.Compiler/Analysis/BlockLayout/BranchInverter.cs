// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// An ordered comparison has no such branch without its operands' type: a NaN takes neither blt nor bge.
internal sealed class BranchInverter : IBranchInverter
{
    public CilOperation? Invert(CilOperation branch) => branch switch
    {
        CilOperation.BranchIfTrue => CilOperation.BranchIfFalse,
        CilOperation.BranchIfFalse => CilOperation.BranchIfTrue,
        CilOperation.BranchIfEqual => CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfNotEqual => CilOperation.BranchIfEqual,
        _ => null,
    };
}
