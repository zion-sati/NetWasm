// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IFreshArrayInstructionTracker
{
    // Applies the instruction to the slots and locals; false when its effect on the stack is not known here, so the
    // next instruction's entry stack settles it.
    bool Track(CilInstruction instruction, List<FreshArrayFact> slots, Dictionary<int, int> locals, IReadOnlySet<int> exposed);
}
