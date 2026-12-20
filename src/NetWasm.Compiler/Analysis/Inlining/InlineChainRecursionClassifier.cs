// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// An inline is recursive where the callee is the method being compiled or one whose body the call was copied out of
// (CilInstruction.InlinedFrom), as .NET's JIT refuses an inline of the exact instantiation anywhere on the inline chain
// (dotnet/runtime src/coreclr/jit/fginline.cpp, IsDisallowedRecursiveInline). A recursive call is then inlined once
// at most, where a check of the caller alone let each round inline it again; a method the body inlined at another
// call, beside this one, is no reason to refuse it.
internal sealed class InlineChainRecursionClassifier : IRecursiveInlineClassifier
{
    public bool Classify(MethodInstanceModel caller, CilInstruction call, MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(callee);
        return callee.CanonicalName == caller.CanonicalName || InlineChain.Contains(call.InlinedFrom, callee.CanonicalName);
    }
}
