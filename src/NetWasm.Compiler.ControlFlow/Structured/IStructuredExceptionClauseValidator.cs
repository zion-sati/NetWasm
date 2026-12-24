// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredExceptionClauseValidator
{
    // Fails unless the clause's source range, catch type, handler block and filter facts agree with its kind and the method's blocks.
    void Validate(StructuredExceptionClause clause, StructuredMethod method);
}
