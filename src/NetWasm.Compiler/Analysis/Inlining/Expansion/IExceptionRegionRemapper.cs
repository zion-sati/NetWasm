// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface IExceptionRegionRemapper
{
    // The region around the same code where its instructions landed.
    CilExceptionRegion Remap(CilExceptionRegion region, IReadOnlyDictionary<int, int> offsets);
}
