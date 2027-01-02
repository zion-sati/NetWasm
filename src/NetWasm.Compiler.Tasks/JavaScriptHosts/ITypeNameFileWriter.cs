// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

internal interface ITypeNameFileWriter
{
    /// <summary>Writes the names of a type-symbols sidecar's types as the JSON that a JavaScript host reads.</summary>
    void Write(string typeSymbolsPath, string outputPath);
}
