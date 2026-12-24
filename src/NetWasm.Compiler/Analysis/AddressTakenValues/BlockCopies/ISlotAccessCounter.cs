// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal interface ISlotAccessCounter
{
    // Where each local is stored, how often it is loaded and which have their address taken.
    SlotAccesses Count(IReadOnlyList<CilInstruction> instructions);
}
