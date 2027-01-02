// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFusionStep
{
    // Fuses once, each step of it bringing in no more than the limit.
    FusionAttempt Fuse(MethodInstanceModel method, CilMethodBody body, int maximumInstructions);
}
