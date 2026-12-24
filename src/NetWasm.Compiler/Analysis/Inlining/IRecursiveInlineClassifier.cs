// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// Whether inlining a method at a call would inline it into itself.
internal interface IRecursiveInlineClassifier
{
    bool Classify(MethodInstanceModel caller, CilInstruction call, MethodInstanceModel callee);
}
