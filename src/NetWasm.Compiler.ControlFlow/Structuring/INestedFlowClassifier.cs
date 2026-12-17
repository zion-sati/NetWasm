// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A group's protected code, and its nested groups in that code in try order, as ExceptionGroupStructurer gives them.
internal sealed record NestedFlowGroup(ExceptionGroupSource Source, ExceptionGroupSource[] ProtectedChildren);

internal interface INestedFlowClassifier
{
    // The groups whose protected code needs dynamic nesting: a transfer between the parts their nested groups divide
    // it into that is not the step from one part to the next part's entry.
    IReadOnlySet<ExceptionGroupSource> Classify(ControlFlowStructuringState state, IReadOnlyList<NestedFlowGroup> groups);
}
