// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownArgumentCopyClassifier
{
    // Whether a call may reach a copy of the method: one whose body is its own IL, decoded.
    bool Copies(MethodInstanceModel callee);
}

// A call the compiler handles by its target stays a call to the method, whose body is a placeholder. An [Intrinsic]
// method the compiler does not handle runs its IL like any other (desktop's JIT expands such methods for constant
// arguments, as string.Equals with a StringComparison), so it is copied like any other. So is a [NoInlining] method: a
// copy shares its definition, so it stays a call that is never inlined, and its frames read as the method's.
internal sealed class KnownArgumentCopyClassifier(ICompilerHandledCallClassifier handledCalls) : IKnownArgumentCopyClassifier
{
    private readonly ICompilerHandledCallClassifier _handledCalls = handledCalls ?? throw new ArgumentNullException(nameof(handledCalls));

    public bool Copies(MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        var definition = callee.Definition;
        return callee.KnownArguments is null && definition.HasBody && !definition.IsRuntimeAsync &&
            definition.RuntimeAsyncBodyOf is null && definition.LoopTwinOf is null && definition.UnsafeAccessor is null &&
            !definition.IsAbstract && !_handledCalls.Handles(callee);
    }
}
