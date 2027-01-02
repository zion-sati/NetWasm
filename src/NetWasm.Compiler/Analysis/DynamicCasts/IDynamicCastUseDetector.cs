// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.DynamicCasts;

internal interface IDynamicCastUseDetector
{
    // Whether the rewriter may change the body. False only where it surely does not.
    bool Detect(ManagedMethodBody method);
}
