// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFusionSizeDecider
{
    // Whether a fusion may stay for its size: what its calls brought in as written, and the bodies without and with it.
    bool Fits(int broughtIn, CilMethodBody before, CilMethodBody fused);
}
