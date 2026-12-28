// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// An edit reaches only the solution's own assemblies, and one of a compiled method writes that method again.
internal sealed class UncompiledMethodSelector : IUncompiledMethodSelector
{
    public ImmutableHashSet<EntityKey> Select(ImmutableHashSet<EntityKey> read, IReadOnlySet<string> assemblies, IReadOnlySet<EntityKey> compiled)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(assemblies);
        ArgumentNullException.ThrowIfNull(compiled);
        return [.. read.Where(method => assemblies.Contains(method.Assembly.Name) && !compiled.Contains(method))];
    }
}
