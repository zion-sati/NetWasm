// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

// What tracing a block copy's operands reads: where each stack slot came from, the instructions, and how they use the locals.
internal sealed record CopyScan(StackSlotProducers Producers, IReadOnlyList<CilInstruction> Instructions, SlotAccesses Accesses);
