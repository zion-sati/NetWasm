// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IEditedSymbolPlanner
{
    // The symbols an edited method's locations take, its own symbol's name given, out of what it held; a new one takes the
    // next ID. Names gives every symbol's name by ID and gets the new ones.
    EditedMethodSymbols Plan(EditedMethodSymbols held, ImmutableArray<WasmSourceLocation> locations, List<string?> names);
}
