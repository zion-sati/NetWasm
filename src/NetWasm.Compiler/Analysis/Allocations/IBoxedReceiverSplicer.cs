// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IBoxedReceiverSplicer
{
    // The body with each site's box replaced by a copy in a new local, and its call made a constrained call on it.
    CilMethodBody Splice(CilMethodBody body, IReadOnlyList<BoxedReceiverSite> sites);
}
