// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// The tries of a module with a throw. The module's optimizer knows which functions can throw, and drops the handlers around calls of
// the others.
internal sealed class ThrowsAndCallsThrow : IProtectedCodeThrowClassifier
{
    public bool Classify(StructuredMethod method, StructuredExceptionGroup group)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(group);
        // Only a finally runs without an exception. The other handlers' code belongs to the method all the same.
        return group.Clauses.Any(static clause => clause.Kind != CilExceptionRegionKind.Finally) ||
            ThrowingCode.CanThrow(method, group.TryOffset, group.TryLength);
    }
}
