// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface ISplitRegionReader
{
    // The exception regions of the code written for the split, an inner one before the one around it.
    ImmutableArray<CilExceptionRegion> Read(LabeledCode code, RegionSplit split);
}
