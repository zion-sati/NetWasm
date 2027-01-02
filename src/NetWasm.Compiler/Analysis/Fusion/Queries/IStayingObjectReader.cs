// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IStayingObjectReader
{
    // Those of the constructions, by index in the body, whose object nothing in the method is seen to let go.
    IReadOnlyList<int> Read(CilMethodBody body, IReadOnlyList<int> constructions);
}
