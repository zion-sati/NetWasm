// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface ICarriedReadCollector
{
    // The candidates a loop holds, each with what rides along with the loop's own test; null where one cannot.
    List<(ByRefCandidate Candidate, List<ByRefInnerReads> Inners)>? Collect(
        ImmutableArray<CilInstruction> instructions,
        List<ByRefCandidate> candidates,
        int head,
        int back,
        ByRefLoopCondition range,
        List<(int Target, int Source)> nested,
        HashSet<(bool Argument, int Index)> written,
        HashSet<int> targets);
}
