// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface ILibraryCallReader
{
    // The name of the System library's method that the instruction calls, or null when it calls none.
    string? MethodName(CilInstruction instruction);
}
