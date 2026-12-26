// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IFusionAttempts
{
    // The body fused in one way after another, each made only when it is asked for.
    IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body);
}
