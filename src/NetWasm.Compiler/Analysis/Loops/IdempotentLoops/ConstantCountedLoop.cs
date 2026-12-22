// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

// `for (counter = K; counter < N; counter += step)` with constants K < N as Roslyn emits it: the jump to its test at Jump,
// the body after it, the counter's four-instruction increment at Increment and the three-instruction test at Condition.
internal readonly record struct ConstantCountedLoop(int Jump, int Increment, int Condition, int Counter);
