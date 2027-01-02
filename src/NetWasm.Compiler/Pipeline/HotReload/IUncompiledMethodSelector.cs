// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>The methods of the solution's own assemblies, of those a compile read, that have no function in the program.</summary>
internal interface IUncompiledMethodSelector
{
    ImmutableHashSet<EntityKey> Select(ImmutableHashSet<EntityKey> read, IReadOnlySet<string> assemblies, IReadOnlySet<EntityKey> compiled);
}
