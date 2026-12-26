// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

internal interface ILazyPieceBodyStubber
{
    // The body a piece's lambda has while the piece is not loaded: it returns what `unknown` (LazyModuleHost.Unknown)
    // returns, as the lambda's own return type.
    CilMethodBody Stub(CilMethodBody body, MethodInstanceModel lambda, MethodInstanceModel unknown);
}
