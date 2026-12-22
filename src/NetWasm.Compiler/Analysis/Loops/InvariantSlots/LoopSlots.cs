// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

// The slots a loop's test reads, in order, those it reads through a managed address, and its element range test.
internal sealed record LoopSlots(ImmutableArray<Slot> Slots, IReadOnlySet<Slot> Addressed, Arrays.LoopElementRanges? Ranges);
