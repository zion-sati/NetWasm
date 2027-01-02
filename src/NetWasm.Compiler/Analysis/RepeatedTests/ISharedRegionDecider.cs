// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

internal interface ISharedRegionDecider
{
    // Whether the same protected blocks and handlers hold both instructions, given by their offsets.
    bool Share(CilMethodBody body, int one, int other);
}
