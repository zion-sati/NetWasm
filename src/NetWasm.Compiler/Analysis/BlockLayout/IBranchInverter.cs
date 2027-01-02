// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal interface IBranchInverter
{
    // The branch taken exactly when this one is not, whatever the operands' type, or null.
    CilOperation? Invert(CilOperation branch);
}
