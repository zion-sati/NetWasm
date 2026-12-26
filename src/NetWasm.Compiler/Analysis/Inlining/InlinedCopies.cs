// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining;

// The bodies a call stands in, out to the outermost copy of the method it calls: how many of them are that method's, and
// how many there are. Both are zero unless the call recurses.
internal readonly record struct InlinedCopies(int OfCallee, int Bodies)
{
    // The method calls itself, and not through another method.
    public bool CallsItself => OfCallee == Bodies;
}
