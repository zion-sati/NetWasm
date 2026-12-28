// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface ILoopFieldOwnerFinder
{
    // The struct locals a loop addresses, or the objects whose fields a loop reads and that nothing else refers to when they
    // come to their locals.
    ImmutableArray<LoopFieldOwner> Find(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RoslynLoop> loops);
}
