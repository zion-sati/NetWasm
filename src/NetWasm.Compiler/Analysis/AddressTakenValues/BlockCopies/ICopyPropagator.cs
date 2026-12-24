// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ICopyPropagator
{
    // Each folded copy, ldloc source then stloc destination, whose destination nothing else stores or addresses and the
    // copy's block alone reads, after it, of a source nothing stores or addresses after the copy's own read: those reads
    // take the source, and the copy goes.
    CilMethodBody Propagate(CilMethodBody body, HashSet<int> folded);
}
