// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ISuspensionCollector
{
    // Where calls of the methods can wait, by the method's canonical name; only of the named assemblies' methods, and
    // only of those that can wait.
    FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Collect(IEnumerable<ManagedMethodBody> methods, IReadOnlySet<string> assemblies,
        IFieldRepository fields);
}
