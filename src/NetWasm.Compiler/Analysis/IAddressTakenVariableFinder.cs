// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IAddressTakenVariableFinder
{
    // The locals (Argument false) and arguments (Argument true) whose address the instructions take.
    HashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions);
}
