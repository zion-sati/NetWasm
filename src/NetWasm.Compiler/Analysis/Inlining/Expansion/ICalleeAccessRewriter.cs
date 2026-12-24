// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface ICalleeAccessRewriter
{
    // The callee's instruction with its arguments and locals the caller's: at the call's source offset, its own offsets
    // unset.
    CilInstruction Rewrite(CilInstruction instruction, InlinedCall call, CalleeLocals locals);
}
