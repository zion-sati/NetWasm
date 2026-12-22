// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredExceptionGroupValidator
{
    // Fails unless the group is listed under its own identity and its protected range, protected blocks, continuations and
    // clauses agree with the method's blocks.
    void Validate(StructuredExceptionGroupId key, StructuredExceptionGroup group, StructuredMethod method);
}
