// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IAddressTakenLocalFinder
{
    // The locals whose address the method takes: a reference to one can be written through at any later point.
    IReadOnlySet<int> Find(CilMethodBody body);
}
