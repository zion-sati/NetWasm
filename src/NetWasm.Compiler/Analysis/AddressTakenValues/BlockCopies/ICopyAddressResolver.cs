// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ICopyAddressResolver
{
    // The local whose address the operand carries: an ldloca behind native-int conversions, Unsafe's views of the same
    // address and temporaries, each instruction of which joins the chain.
    int? Resolve(CopyScan scan, int consumer, int slot, List<int> chain);
}
