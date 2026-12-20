// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops;

// A loop as Roslyn emits it: the jump to its test at Jump, the test from Condition, and the branch back to the body
// that ends the test at End.
internal readonly record struct RoslynLoop(int Jump, int Condition, int End);
