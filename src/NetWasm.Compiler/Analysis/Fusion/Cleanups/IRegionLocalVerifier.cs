// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IRegionLocalVerifier
{
    // Whether what a local holds in the region, a try with its handler, ends there: no code after the region reads the local
    // before something else is stored in it.
    bool EndsWith(CilMethodBody body, int local, CilExceptionRegion region);
}
