// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IImplicitExceptionDiscoveryFactory
{
    // With failed checks that trap, no instruction needs an exception of its own.
    IImplicitExceptionDiscovery Create(
        IMethodRepository methods,
        ISymbolFormatter symbols,
        IRuntimeIntrinsicRegistry intrinsics,
        bool failedChecksTrap);
}
