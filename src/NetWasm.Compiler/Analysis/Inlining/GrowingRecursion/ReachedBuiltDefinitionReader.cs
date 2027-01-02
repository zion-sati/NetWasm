// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;

// What a method builds, and what the methods it hands its parameters to build around theirs: Chain<T>.Deep that calls Next<T>,
// which makes a Chain<List<T>>, comes back to itself as one that makes it does.
internal sealed class ReachedBuiltDefinitionReader(IBuiltDefinitionReader definitions) : IBuiltDefinitionReader
{
    private readonly IBuiltDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public BuiltDefinitions Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var types = new HashSet<CliTypeIdentity>();
        var methods = new HashSet<EntityKey>();
        var reached = new Dictionary<EntityKey, MethodInstanceModel> { [method.Definition.Key] = method };
        var left = new Stack<MethodInstanceModel>([method]);
        while (left.TryPop(out var next))
        {
            var built = _definitions.Read(next);
            types.UnionWith(built.Types);
            methods.UnionWith(built.Methods);
            foreach (var callee in built.Callees)
            {
                if (reached.TryAdd(callee.Definition.Key, callee)) left.Push(callee);
            }
        }
        return new(types, methods, reached.Values);
    }
}
