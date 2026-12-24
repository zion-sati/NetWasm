// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface ICalleeWriter
{
    // Writes the callee's body in the call's place.
    void Write(InlinedCall call, InliningOutput output);
}
