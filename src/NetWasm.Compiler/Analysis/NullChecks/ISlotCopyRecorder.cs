// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

internal interface ISlotCopyRecorder
{
    // Records a store to the slot in the copies, which map a slot to all the slots that hold its value, itself among
    // them: of the value loaded from the source, which still holds it, or of one no other slot is known to hold.
    void Record(Dictionary<Slot, HashSet<Slot>> copies, Slot slot, Slot? source);
}
