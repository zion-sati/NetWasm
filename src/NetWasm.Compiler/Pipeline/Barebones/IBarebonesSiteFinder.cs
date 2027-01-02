// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesSiteFinder
{
    // Every construct of the program's reached methods that a barebones program may not have, each once.
    ImmutableArray<BarebonesSite> Find(ProgramReachability program, CompilerOptions options);
}
