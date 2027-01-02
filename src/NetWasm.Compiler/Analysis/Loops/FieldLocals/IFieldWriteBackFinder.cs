// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IFieldWriteBackFinder
{
    // The loop's instructions that need the field's value in memory, when it can stay out of memory until one of them or
    // the end of the loop; null when each store has to write it. held: every field the loop holds in a local. skippable: the
    // loop's instructions an iteration can go by without, from the one after its jump.
    ImmutableArray<int>? Find(LoopFieldMethod method, RoslynLoop loop, LoopField field, ImmutableArray<LoopField> held, bool[] skippable);
}
