// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IValueStartFinder
{
    // The first instruction of the one value that ends at end, read back by stack effects no further than head; null
    // where an instruction's effect is unknown, an instruction pushes more than the value needs, or head comes first.
    int? Find(ImmutableArray<CilInstruction> instructions, int end, int head);
}
