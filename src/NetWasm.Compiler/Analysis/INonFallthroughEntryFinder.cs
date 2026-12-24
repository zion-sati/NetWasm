// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface INonFallthroughEntryFinder
{
    // The offsets that control can reach other than by falling through from the instruction before: branch targets and
    // the bounds of each exception region's try, handler and filter.
    IReadOnlySet<int> Find(CilMethodBody body);
}
