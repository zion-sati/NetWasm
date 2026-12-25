// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IMovedLineNamer
{
    // Gives the symbols a method's code takes the names its lines have now; false, with every name as it was, when its
    // lines start at other places of the code.
    bool TryName(EditedMethodSymbols symbols, ImmutableArray<WasmSourceLocation> now, List<string?> names);
}
