// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal interface IOriginTransfer
{
    // Moves the block's origins past one instruction, recording the slots it stores a constructed object to once.
    void Apply(CilInstruction instruction, BlockOrigins state, ReceiverSlotUses slots, IDictionary<Slot, int> constructedStores);
}
