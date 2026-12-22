// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IBranchTargetFinder
{
    // The offsets a branch enters at; where protected regions and their handlers start is the caller's to add.
    IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions);
}
