// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IKeptBlockWriter
{
    // Adds a block outside the parts as it is: in its own place, or in the copy of the region's handler for a part.
    void Write(LabeledCode code, RegionSplit split, BasicBlock block, int? handlerOf);
}
