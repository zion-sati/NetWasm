// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

// A counted loop's frame: its counter, which its last statement steps by one, the statements before that step, the code
// that pushes its end, and the locals an iteration writes, the counter among them.
internal sealed record ElementwiseLoopHeader(int Counter, CilInstruction[] Body, CilInstruction[] End, HashSet<int> Written);
