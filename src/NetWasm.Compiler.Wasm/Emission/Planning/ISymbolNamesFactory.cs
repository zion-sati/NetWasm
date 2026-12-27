// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface ISymbolNamesFactory
{
    // The names a running program shows, by ID. IDs start at 1.
    ISymbolNames Create(IReadOnlyDictionary<int, string> running);
}
