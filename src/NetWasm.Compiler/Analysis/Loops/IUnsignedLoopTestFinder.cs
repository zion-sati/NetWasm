// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IUnsignedLoopTestFinder
{
    // The offsets of the branches back that a loop takes while its counter is below a bound, both read without a sign.
    IReadOnlySet<int> Find(CilMethodBody body);
}
