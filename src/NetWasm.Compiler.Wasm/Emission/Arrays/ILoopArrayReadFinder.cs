// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface ILoopArrayReadFinder
{
    // The accessed arrays of which every turn of the loop with these instructions reads the same: the shape of one of several
    // dimensions, or the length and the place of one element.
    IReadOnlySet<ArrayReferenceSlot> Find(
        IReadOnlyList<CilInstruction> loop, IReadOnlyDictionary<int, ArrayReferenceSlot> accesses, IReadOnlySet<ArrayReferenceSlot> grids);
}
