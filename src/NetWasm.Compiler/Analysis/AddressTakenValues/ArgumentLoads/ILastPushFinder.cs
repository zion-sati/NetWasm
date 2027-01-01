// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface ILastPushFinder
{
    // Where the pushes of what is at hand right before a call start, and how many of its arguments they are. Entries: the
    // offsets another instruction than the one before goes to.
    (int Start, int Pushed) Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int call, int arguments);
}
