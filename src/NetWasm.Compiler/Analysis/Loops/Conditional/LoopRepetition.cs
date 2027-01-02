// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A loop's own instructions, in order and without a gap, entered at the one at index Test, and left behind the last or by a
// branch out of them.
internal sealed record LoopRepetition(ImmutableArray<CilInstruction> Instructions, int Test);
