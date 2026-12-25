// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class StackTraceMethodClassifier : IStackTraceMethodClassifier
{
    // .NET's StackTrace.ShowInStackTrace: a method marked StackTraceHidden, or
    // whose type is, and an AggressiveInlining method record no frame, so a trace
    // starts where a throw helper was called. Nor does a runtime-async method's
    // entry where its separate body is compiled: the body's frame stands for the
    // method, under its name. Nor does a loop twin: it runs in its method's frame.
    public bool IsShown(MethodDefinitionModel method, IReadOnlySet<EntityKey> compiled)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(compiled);
        return !method.IsStackTraceHidden && !method.IsAggressiveInlining && method.LoopTwinOf is null &&
            !(method.RuntimeAsyncBody is { } body && compiled.Contains(body));
    }
}
