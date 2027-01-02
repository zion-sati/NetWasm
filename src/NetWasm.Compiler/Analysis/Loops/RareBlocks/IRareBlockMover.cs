// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal interface IRareBlockMover
{
    // The body with the rare blocks of each loop behind it. No block is one of two loops: what follows it in the inner one is
    // that loop's closing branch, which is no part of the outer one's step and test.
    MovedCode Move(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RareBlockLoop> loops);
}
