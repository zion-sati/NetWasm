// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

/// <summary>What a program's native libraries link against.</summary>
/// <param name="Functions">The functions the program calls in the libraries.</param>
/// <param name="Archives">The libraries' archives, in the order the linker searches them.</param>
/// <param name="StaticDataEnd">Where the program's static data ends and the libraries' begins.</param>
/// <param name="FunctionTableSize">The first elements of the function table, which are the program's.</param>
/// <param name="Target">The program's address size.</param>
/// <param name="WorkingDirectory">Where the link keeps its files while it runs.</param>
public sealed record NativeLibraryLinkRequest(
    ImmutableArray<string> Functions,
    ImmutableArray<string> Archives,
    int StaticDataEnd,
    int FunctionTableSize,
    WasmTarget Target,
    string WorkingDirectory)
{
    // The functions the program calls as a library's and defines itself.
    public ImmutableHashSet<string> OwnFunctions { get; init; } = [];
}
