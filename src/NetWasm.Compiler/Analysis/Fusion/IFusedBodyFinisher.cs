// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFusedBodyFinisher
{
    // The body without what its replaced objects left behind, or none where it stays too long for what the fusion brought in
    // and what the method is without it.
    CilMethodBody? Finish(CilMethodBody body, int broughtIn, CilMethodBody unfused);
}
