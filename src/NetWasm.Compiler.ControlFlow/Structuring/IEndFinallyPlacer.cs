// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Moves a finally or fault handler's endfinally to the handler's end.
internal interface IEndFinallyPlacer
{
    StructuredSequenceDraft Place(StructuredSequenceDraft handler);
}
