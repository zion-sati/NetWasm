// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFusionGainDecider
{
    // Whether the fused body makes up for the code a fusion added to the one before it.
    bool Gains(CilMethodBody before, CilMethodBody fused);
}
