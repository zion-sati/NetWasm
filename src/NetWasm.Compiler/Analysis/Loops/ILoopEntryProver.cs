// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopEntryProver
{
    // Whether the loop's test passes on entry, so its body runs at least once.
    bool Enters(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop);
}
