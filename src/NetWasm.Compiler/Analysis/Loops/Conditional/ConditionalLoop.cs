// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A counted loop to read for its one condition, entered by a jump to the offset Test. What its vector loop leaves runs in a copy
// of Repetition or, without one, in the loop itself.
internal sealed record ConditionalLoop(int Test, ElementwiseLoopHeader Header, LoopPreparation Preparation, LoopRepetition? Repetition = null);
