// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// What a fusion brings in is mostly gone once its objects are, as an iterator's states and the checks of its source are.
// So it fits by what it brought in, or by what the body has grown by in the end.
internal sealed class FusionSizeDecider(int budget) : IFusionSizeDecider
{
    public bool Fits(int broughtIn, CilMethodBody before, CilMethodBody fused)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(fused);
        return broughtIn <= budget || fused.NonNopInstructionCount - before.NonNopInstructionCount <= budget;
    }
}
