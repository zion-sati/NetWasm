// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

// The fields of objects a loop does not change, each loaded once into a local of its own. The objects, and the arrays whose
// lengths it reads, are tested for null once.
internal interface IInvariantFieldLoads
{
    // The code with each load of a field of an object in a local replaced by its local; null when it is not a standalone
    // computation over values the loop does not change. code names no local the loop writes.
    FieldLoadReplacement? Replace(ImmutableArray<CilInstruction> code);
}
