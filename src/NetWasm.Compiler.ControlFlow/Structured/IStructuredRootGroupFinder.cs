// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredRootGroupFinder
{
    // The groups of the exception regions in the sequence's code, in reading order, but not those inside the groups' own
    // code: the outermost regions.
    IReadOnlyList<StructuredExceptionGroupId> Find(StructuredSequence sequence);
}
