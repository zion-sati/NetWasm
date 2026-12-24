// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Structures a range of a method's code in which each of the groups is placed where its try starts.
internal interface INestedGroupRangeStructurer
{
    StructuredSequenceDraft Structure(
        ControlFlowStructuringState state,
        int offset,
        int length,
        IReadOnlyList<StructuredExceptionGroupDraft> groups);
}
