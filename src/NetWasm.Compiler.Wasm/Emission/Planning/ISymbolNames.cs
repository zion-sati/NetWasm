// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>The names of a program's stack-trace symbols by ID, from 1; null for an ID no symbol has.</summary>
internal interface ISymbolNames
{
    // One more than the last ID given out.
    int NextId { get; }

    [DisallowNull]
    string? this[int id] { get; set; }

    // Gives out the next ID.
    int Add(string name);
}
