// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal interface IStructuredTransferEndValidator
{
    // That no path reaches the sequence's end.
    void Validate(StructuredSequence sequence, StructuredMethod method);
}
