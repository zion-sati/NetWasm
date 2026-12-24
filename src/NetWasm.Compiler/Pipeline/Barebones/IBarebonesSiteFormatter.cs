// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesSiteFormatter
{
    // Each site's method, position and construct, in the order of the methods' names and then of their code.
    ImmutableArray<string> Format(
        ImmutableArray<BarebonesSite> sites,
        MetadataCompilationSnapshot metadata,
        ISymbolFormatter symbols,
        CompilerOptions options);
}
