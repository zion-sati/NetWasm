// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FlagVersioning;

internal interface IFlagLocalFinder
{
    // The locals that are only ever 0 or 1, with their uses, in the order of their numbers.
    IReadOnlyList<(int Local, LocalUses Uses)> Find(CilMethodBody body);
}
