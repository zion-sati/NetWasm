// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;

namespace NetWasm.Compiler.Analysis.Loops.CheckedSpans;

internal interface ISpanAddressTestWriter
{
    // What a test ahead of a loop proves of these accesses, one at least: that no element's address is zero.
    LoopElementRanges Write(ImmutableArray<CheckedSpanAccess> accesses);
}
