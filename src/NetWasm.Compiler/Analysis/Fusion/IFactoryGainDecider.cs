// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFactoryGainDecider
{
    // Whether the objects the calls inlined into the body brought are gone from the fused one.
    bool Gains(CilMethodBody body, CilMethodBody inlined, CilMethodBody fused);
}
