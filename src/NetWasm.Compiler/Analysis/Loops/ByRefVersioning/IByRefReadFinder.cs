// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefReadFinder
{
    // The reads through Unsafe.Add the range covers; none where the loop reads only fixed elements.
    List<ByRefRead> Find(
        CilMethodBody body,
        ByRefLoopCondition range,
        List<(bool Argument, int Index)> stores,
        HashSet<(bool Argument, int Index)> addressed,
        HashSet<int> targets,
        (int Target, int Source)[] branches);
}
