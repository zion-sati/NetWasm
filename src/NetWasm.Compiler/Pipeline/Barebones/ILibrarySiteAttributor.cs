// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface ILibrarySiteAttributor
{
    // The sites with CoreLib's own replaced by the program's calls that reach them.
    ImmutableArray<BarebonesSite> Attribute(ImmutableArray<BarebonesSite> sites, ProgramReachability program);
}
