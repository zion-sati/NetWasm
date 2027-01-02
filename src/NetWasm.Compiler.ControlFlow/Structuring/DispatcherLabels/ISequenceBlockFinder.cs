// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface ISequenceBlockFinder
{
    // The blocks whose code the sequence holds, conditions included.
    IReadOnlySet<int> Find(StructuredSequenceDraft sequence);
}
