// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal interface IStructuredBlockTableValidator
{
    // The method's blocks and what each one's exit names.
    void Validate(StructuredMethod method);
}
