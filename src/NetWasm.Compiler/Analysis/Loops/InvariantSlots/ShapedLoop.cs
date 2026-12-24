// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

// A loop of the shape: entered by the jump just before Head into its condition at Condition, and at Entries, the other
// branches into it from outside, all to its condition; Back is the branch back to Head. Nested: it holds a loop.
internal sealed record ShapedLoop(int Head, int Condition, int Back, ImmutableArray<int> Entries, bool Nested);
