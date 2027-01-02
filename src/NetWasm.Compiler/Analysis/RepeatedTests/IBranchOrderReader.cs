// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

internal interface IBranchOrderReader
{
    // What the conditional branch tests, or null for an instruction that is not one.
    BranchOrder? Read(CilOperation branch);
}
