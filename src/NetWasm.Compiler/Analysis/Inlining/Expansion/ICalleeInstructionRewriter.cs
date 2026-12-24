// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface ICalleeInstructionRewriter
{
    // The callee's instruction as the caller's: its accesses the caller's, its branches where their targets land, its
    // call site and the methods it was inlined through behind the call's.
    CilInstruction Rewrite(CilInstruction instruction, InlinedCall call, CalleeLocals locals, IReadOnlyDictionary<int, int> offsets);
}
