// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IControlTargetFinder
{
    // Every offset control reaches other than by falling through: branch targets and region entries (switches are
    // lowered when IL is decoded). Unlike INonFallthroughEntryFinder's, a region's end is not one.
    IReadOnlySet<int> Find(CilMethodBody body);
}
