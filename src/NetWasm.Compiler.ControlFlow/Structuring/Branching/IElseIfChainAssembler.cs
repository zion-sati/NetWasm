// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// The region of an else-if chain, from its links' bodies and what follows its last link up to the join.
internal interface IElseIfChainAssembler
{
    StructuredRegionDraft Assemble(
        ControlFlowStructuringState state,
        int join,
        IReadOnlyList<ElseIfLink> links,
        IReadOnlyList<StructuredSequenceDraft> bodies,
        StructuredSequenceDraft remainder);
}
