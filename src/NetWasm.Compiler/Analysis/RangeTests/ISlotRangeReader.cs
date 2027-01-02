// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RangeTests;

internal interface ISlotRangeReader
{
    // The comparison whose last instruction is at last, or null when that ends anything else.
    SlotRange? Read(CilMethodBody body, int last);
}
