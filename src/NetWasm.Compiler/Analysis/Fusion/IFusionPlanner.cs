// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IFusionPlanner
{
    // The body's calls to inline so that its new objects can be replaced by their fields: every call an object is passed
    // to, for each object that replacement takes once they are inlined, while what they bring in stays within the limit.
    // Without calls where there is none.
    FusionPlan Plan(MethodInstanceModel method, CilMethodBody body, int maximumInstructions);
}
