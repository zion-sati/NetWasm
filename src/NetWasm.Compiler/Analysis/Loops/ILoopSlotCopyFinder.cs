// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopSlotCopyFinder
{
    // The locals that hold, wherever the loop reads them, what a slot the loop doesn't change holds, each with that slot.
    // Exposed are the slots something takes the address of.
    IReadOnlyDictionary<int, Slot> Find(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop, IReadOnlySet<Slot> exposed);
}
