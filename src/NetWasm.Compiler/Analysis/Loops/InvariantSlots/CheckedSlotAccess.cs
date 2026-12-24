// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

// An access the emitters check, at Index, of the value Slot held, through an address where Address.
internal readonly record struct CheckedSlotAccess(int Index, Slot Slot, bool Address);
