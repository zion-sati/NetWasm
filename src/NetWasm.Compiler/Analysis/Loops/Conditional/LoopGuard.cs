// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The conditional branch of a loop body at Branch: the body up to it computes its operands, and the statements after it
// run in the iterations that match. Taken: an iteration matches when the branch is taken. Exits: a matching iteration
// leaves the loop; otherwise it runs the statements after the branch and goes on.
internal readonly record struct LoopGuard(int Branch, bool Taken, bool Exits);
