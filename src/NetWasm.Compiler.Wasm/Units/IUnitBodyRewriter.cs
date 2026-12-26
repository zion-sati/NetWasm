// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitBodyRewriter
{
    // Copies a function body with integers written anew, as the compiler encodes them. The edits are in the body's order.
    UnitRewrittenBody Rewrite(ReadOnlySpan<byte> body, ReadOnlySpan<UnitBodyEdit> edits);
}
