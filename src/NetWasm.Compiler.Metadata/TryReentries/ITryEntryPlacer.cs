// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface ITryEntryPlacer
{
    // Where each instruction and each entry point lands.
    TryEntryPlacement Place(
        ImmutableArray<CilInstruction> instructions,
        TryEntryPlan plan,
        IReadOnlyDictionary<int, TryReentry> reentries);
}
