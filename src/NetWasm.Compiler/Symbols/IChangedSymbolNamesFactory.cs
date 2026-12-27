// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Symbols;

internal interface IChangedSymbolNamesFactory
{
    // The names of a method-symbols sidecar the compiler kept. A program that gave out more IDs says which is its next.
    IChangedSymbolNames Create(byte[] methodSymbols, int? nextId);
}
