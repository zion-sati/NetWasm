// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>Reads the code of one function of a module.</summary>
public interface IModuleFunctionBodyReader
{
    // Position counts the module's own functions: those it imports have no code.
    ReadOnlyMemory<byte> Read(byte[] application, int position);
}
