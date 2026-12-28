// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IExceptionRegionRemover
{
    // The body without the regions: what they protected runs unprotected, and their handlers, with the regions inside them, go.
    CilMethodBody Remove(CilMethodBody body, IReadOnlyCollection<CilExceptionRegion> regions);
}
