// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IHandlerThrowClassifier
{
    // Whether an exception can leave the clause's handler.
    bool Classify(StructuredMethod method, StructuredExceptionClause clause);
}
