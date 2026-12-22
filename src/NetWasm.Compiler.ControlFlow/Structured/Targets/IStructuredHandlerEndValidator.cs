// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal interface IStructuredHandlerEndValidator
{
    // That an endfinally ends its handler.
    void Validate(StructuredSequence handler, StructuredMethod method);
}
