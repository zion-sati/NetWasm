// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IKeptSuspensionReader
{
    // Where calls may wait once a compile's program runs: in its own methods, and in those an edit took away while the
    // program ran on.
    FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Read(CompilationInputObservation inputs, ReachableProgram program);
}
