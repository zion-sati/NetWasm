// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal interface IStructuredOccurrenceValidator
{
    // Where a block's occurrence stands: whether it may end in a condition, and the continuation a leave takes.
    void Validate(
        StructuredBlockOccurrence occurrence,
        StructuredMethod method,
        StructuredExceptionGroupId? activeGroup,
        bool allowConditional);
}
