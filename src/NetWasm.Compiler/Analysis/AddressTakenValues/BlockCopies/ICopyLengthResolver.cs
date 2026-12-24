// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ICopyLengthResolver
{
    // The copy's length: a constant or a size, behind conversions and temporaries.
    CopyLength? Resolve(CopyScan scan, int consumer, int slot, List<int> chain);
}
