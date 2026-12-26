// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// Counts the copies of a method's body that a call of the method stands in, and the bodies between them.
internal interface IInlinedCopyCounter
{
    InlinedCopies Count(MethodInstanceModel caller, CilInstruction call, MethodInstanceModel callee);
}
