// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface IUntestableSlotFinder
{
    // The slots no test can spare a check of: those whose address the method takes, and arguments fixed to null.
    HashSet<Slot> Find(CilMethodBody body);
}
