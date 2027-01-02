// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IStructuredMethodLayoutBuilder
{
    // Throws a StructuredMethodValidationException for a method this layout has no form for.
    StructuredMethodLayout Build(ValidatedControlFlowGraph validated);
}
