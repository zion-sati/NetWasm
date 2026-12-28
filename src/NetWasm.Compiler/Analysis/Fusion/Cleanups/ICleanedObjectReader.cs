// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface ICleanedObjectReader
{
    // The class of the object a local holds in the region, a try with its handler, or null unless each object the local holds
    // is made for it, outside the region, is only used through it, and is not read after the region.
    CliTypeIdentity? Read(CilMethodBody body, int local, CilExceptionRegion region);
}
