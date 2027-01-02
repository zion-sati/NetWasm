// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IRegionSplitWriter
{
    // The method with the region's parts in its place.
    CilMethodBody Write(RegionSplit split);
}
