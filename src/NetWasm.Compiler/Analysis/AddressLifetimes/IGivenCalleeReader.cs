// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IGivenCalleeReader
{
    // Whether what the block's instruction at the index calls is known, or it calls nothing. callee: the method it gives an
    // address, or a ref struct, to; null when it gives none.
    bool TryRead(AddressedCode code, int index, out AddressedCallee? callee);
}
