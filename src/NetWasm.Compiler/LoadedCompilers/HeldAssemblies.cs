// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The assemblies of the last compile, by path. All of them are used by the next one, but for those an edit changed. That one makes its own, so that
/// nothing stays which it did not ask for: each edit that no build makes has its assembly in another folder.</summary>
internal sealed class HeldAssemblies
{
    public ConcurrentDictionary<string, HeldAssembly> ByPath { get; } = new();

    public ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? TypeForwarders { get; set; }
}
