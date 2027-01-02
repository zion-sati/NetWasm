// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// The handlers of a module with a throw.
internal sealed class HandlersThrowsAndCallsThrow : IHandlerThrowClassifier
{
    public bool Classify(StructuredMethod method, StructuredExceptionClause clause)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(clause);
        return ThrowingCode.CanThrow(method, clause.HandlerOffset, clause.HandlerLength);
    }
}
