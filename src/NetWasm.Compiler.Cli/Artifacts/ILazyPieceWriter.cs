// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ILazyPieceWriter
{
    // Code splitting's pieces beside the core module and their list, which the raw link reads; without pieces, removes the list.
    void Write(string coreModulePath, ImmutableArray<CodeSplittingPiece> pieces);
}
