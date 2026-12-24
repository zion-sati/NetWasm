// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Arranges the tries of a method's exception groups as a tree over its blocks.
internal interface ITryTreeBuilder
{
    TryTree Build(IReadOnlyList<NestedFlowGroup> groups, ControlFlowGraph graph);
}
