// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining;

internal interface ITerminalCallSiteChecker
{
    // Whether the call is a plain call of a static method that returns nothing, that takes the values on the stack
    // and whose every return has an empty stack, and that the next instruction follows.
    bool IsTerminalCall(TerminalContinuationInliningRequest request);
}
