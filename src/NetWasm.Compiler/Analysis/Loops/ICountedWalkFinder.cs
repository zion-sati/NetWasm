// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ICountedWalkFinder
{
    // The walks whose head nothing enters but the back edge and the
    // instruction before it, which falls through: a prefix after that
    // instruction runs once ahead of the walk.
    IEnumerable<CountedWalk> Find(CilMethodBody body);
}
