// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A patch replaces the methods of the assemblies the build names, as edited, and the functions the compiler writes for
// the whole program's delegates and shared virtual calls, which gain the patch's own methods.
internal sealed class SlottedFunctionSelector : ISlottedFunctionSelector
{
    public ImmutableArray<int> Select(CompilerOptions options, ReachableProgram program, FunctionIndexMap? functions)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.HotReloadAssemblies.IsEmpty) return [];
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(functions);
        var own = options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal);
        var indices = new SortedSet<int>();
        foreach (var (method, index) in functions.DirectMethods)
        {
            if (own.Contains(method.Assembly.Name)) indices.Add(index.Value);
        }
        foreach (var (name, body) in program.ConstructedMethods)
        {
            if (own.Contains(body.Method.Definition.Key.Assembly.Name) && functions.ConstructedMethods.TryGetValue(name, out var index))
                indices.Add(index.Value);
        }
        indices.UnionWith(functions.DelegateInvokeHelpers.Values.Concat(functions.DelegateMulticastHelpers.Values)
            .Concat(functions.SharedVirtualDispatches.Values).Select(static index => index.Value));
        return [.. indices];
    }
}
