// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ITemporaryResolver
{
    // A temporary's load, when the temporary is stored once and read once, in the same block before its load, and its
    // address is never taken: the producer of the stored value, with the load and the store joining the chain.
    int? Resolve(int load, CopyScan scan, List<int> chain);
}
