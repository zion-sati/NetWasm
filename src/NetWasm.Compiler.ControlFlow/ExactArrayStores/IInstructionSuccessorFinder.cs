// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public interface IInstructionSuccessorFinder
{
    // The indices of the instructions control goes to from the one at the index: the next one unless it ends the flow,
    // and its branch target. The offsets give each instruction's index.
    IReadOnlyList<int> Find(CilInstruction instruction, int index, IReadOnlyDictionary<int, int> indexes, int count);
}
