// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The conditions of a loop body, in the order an iteration tests them, each only where those ahead of it hold. An iteration
// that all of them let through matches, and runs the statements after the last. Exits: it leaves the loop by them; otherwise
// it goes on.
internal sealed record LoopGuards(IReadOnlyList<LoopGuard> Tests, bool Exits);
