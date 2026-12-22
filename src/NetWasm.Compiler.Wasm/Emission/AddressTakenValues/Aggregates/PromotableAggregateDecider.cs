// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

// 8 to 16 bytes of whole words with no reference in them.
internal sealed class PromotableAggregateDecider : IPromotableAggregateDecider
{
    public bool Decide(ValueLayout layout) =>
        layout.ReferenceOffsets.IsEmpty &&
        layout.ByReferenceOffsets.IsEmpty &&
        layout.Size is >= 8 and <= 16 &&
        layout.Size % sizeof(int) == 0;
}
