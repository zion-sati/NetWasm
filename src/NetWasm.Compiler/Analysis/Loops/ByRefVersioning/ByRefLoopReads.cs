// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

// A read of base plus the counter and Offset, or, where Constant, of base plus Offset alone (data[50] in a loop over
// data): Base loads the reference, Add is the call and Conversion, if any, the conversion of the index just before
// it.
internal sealed record ByRefRead(int Base, int Add, int? Conversion, int Offset, bool Constant = false);

// A loop to version: what its condition and update prove about its counter, and Entries, the branches from outside
// that reach its condition other than the jump just before its head.
internal sealed record ByRefCandidate(
    int Head, int Condition, int Back, ByRefLoopCondition Counter, List<int> Entries, List<ByRefRead> Reads, List<ByRefInnerReads> Inners);

// An inner loop's reads tested ahead of the loop holding it: its counter starts at Initial on every entry, so its
// range's loads of the counter are that constant, and the rest of its range is what the outer loop leaves alone.
internal sealed record ByRefInnerReads(ByRefLoopCondition Counter, List<ByRefRead> Reads, int Initial);
