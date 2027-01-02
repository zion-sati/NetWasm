// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

internal interface IDroppedPushFinder
{
    // The instruction at the index as a push that is only popped, or null where its value is used or making it has an effect.
    // The entries are the offsets control reaches other than by falling through.
    DroppedPush? Find(IReadOnlyList<CilInstruction> instructions, IReadOnlySet<int> entries, int index);
}
