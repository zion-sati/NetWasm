// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

internal interface IBoxedLocalReader
{
    // The local by its uses, for the type of its first box, or null where it holds none or is used in a way the struct could
    // not stand in for. Boxes of another type are among the others. Code at the offsets in entered runs after more than what
    // is before it.
    BoxedLocal? Read(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int local, LocalUses uses);
}
