// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface ICalleeEntryWriter
{
    // Gives the callee's arguments and locals theirs in the caller, and writes what entering the callee does: storing
    // its arguments, zeroing a constructed value and zeroing the locals it may read before writing.
    CalleeLocals Write(InlinedCall call, InliningOutput output);
}
