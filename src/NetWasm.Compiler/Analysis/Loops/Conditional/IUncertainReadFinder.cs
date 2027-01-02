// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IUncertainReadFinder
{
    // The elements through a reference that a vector would read though an iteration may not. Every iteration that runs reads
    // what always holds, and only some of them the rest; early is whether an iteration may be the loop's last before its count is.
    IReadOnlyList<Element> Find(IEnumerable<ElementwiseNode> always, IEnumerable<ElementwiseNode> rest, bool early);
}
