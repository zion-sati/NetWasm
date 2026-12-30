// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IKeptSuspensionReader
{
    // Where calls may wait once a compile's program runs: in the methods it wrote, and in those the last compile's had, which an
    // edit may have left alone or taken away while the program ran on.
    FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Read(CompilationInputObservation inputs, FrozenDictionary<string, ImmutableArray<SuspensionPoint>> written);
}
