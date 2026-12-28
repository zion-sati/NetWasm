// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// One conditional branch of a loop body, at Branch: the body up to it computes its operands. Taken: an iteration it lets
// through takes the branch.
internal readonly record struct LoopGuard(int Branch, bool Taken);
