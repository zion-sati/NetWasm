// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

// What the whole method says about its arrays and branches: the locals that hold an array of a known length, and the
// offsets a branch enters at.
internal sealed record LoopFacts(IReadOnlyDictionary<int, int> Lengths, IReadOnlySet<int> Entered);
