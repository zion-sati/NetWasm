// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;

// Reads each method definition once.
internal sealed class CachedBuiltDefinitionReader(IBuiltDefinitionReader definitions) : IBuiltDefinitionReader
{
    private readonly IBuiltDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ConcurrentDictionary<EntityKey, BuiltDefinitions> _read = new();

    public BuiltDefinitions Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _read.GetOrAdd(method.Definition.Key, static (_, asked) => asked.Definitions.Read(asked.Method), (Definitions: _definitions, Method: method));
    }
}
