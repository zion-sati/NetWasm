// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal interface ITerminalSuffixReader
{
    // The instructions after the call, when they run straight to the caller's return: no branch, throw, leave,
    // prefix or stack allocation, and the stack at the return is what the caller returns. Otherwise none.
    ImmutableArray<CilInstruction>? Read(TerminalContinuationInliningRequest request);
}
