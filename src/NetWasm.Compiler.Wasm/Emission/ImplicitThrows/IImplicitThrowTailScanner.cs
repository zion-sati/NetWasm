// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

internal interface IImplicitThrowTailScanner
{
    // The body's throws that a fold may move, and what the fold needs to move them; throwFunction is managed.throw's
    // index.
    ImplicitThrowTailScan Scan(byte[] body, int throwFunction);
}
