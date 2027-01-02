// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface IPlacedSymbolChecker
{
    /// <summary>Whether the file is of the same names, by the build ID in its header and its length.</summary>
    bool Check(string path, SymbolSidecarArtifact artifact);
}
