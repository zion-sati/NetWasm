// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;

internal interface IGrownCopyDetector
{
    // Whether the callee is the method an earlier copy on a call's chain is of, with an instantiation the code between that
    // copy and the call, the copy's own included, builds around the copy's.
    bool Detect(MethodInstanceModel callee, MethodInstanceModel copy, InlineChain? inner);
}
