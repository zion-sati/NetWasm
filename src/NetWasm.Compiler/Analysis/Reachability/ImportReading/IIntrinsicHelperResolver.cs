// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IIntrinsicHelperResolver
{
    // The CoreLib method an intrinsic's lowering calls; null for one that calls none.
    MethodInstanceModel? Resolve(RuntimeIntrinsic intrinsic);
}
