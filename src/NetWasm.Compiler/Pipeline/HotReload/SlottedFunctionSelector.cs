// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A patch replaces the methods of the assemblies the build names, as edited; the functions the compiler writes for the whole
// program's delegates and shared virtual calls, which gain the patch's own methods; the methods whose own code lists the
// program's types (IEditDependentMethodFinder); the function that readies the runtime, which a load patch replaces before the
// program starts; and the methods whose bodies hold only while the program does no more than it does (it
// writes a field for the first time, say), which an edit may end.
internal sealed class SlottedFunctionSelector(IEnumerable<IEditDependentMethodFinder> editDependent) : ISlottedFunctionSelector
{
    private readonly ImmutableArray<IEditDependentMethodFinder> _editDependent =
        [.. editDependent ?? throw new ArgumentNullException(nameof(editDependent))];

    public ImmutableArray<int> Select(CompilerOptions options, ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics,
        FunctionIndexMap? functions, ModuleParts? parts)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.HotReloadAssemblies.IsEmpty) return [];
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(intrinsics);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(parts);
        var own = options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal);
        var dependent = _editDependent.SelectMany(finder => finder.Find(program, intrinsics)).ToHashSet(StringComparer.Ordinal);
        dependent.UnionWith(program.ReducedMethods);
        var indices = new SortedSet<int>();
        foreach (var (method, index) in functions.DirectMethods)
        {
            if (own.Contains(method.Assembly.Name) ||
                program.Methods.TryGetValue(method, out var body) && dependent.Contains(body.Method.CanonicalName))
            {
                indices.Add(index.Value);
            }
        }
        foreach (var (name, body) in program.ConstructedMethods)
        {
            if ((own.Contains(body.Method.Definition.Key.Assembly.Name) || dependent.Contains(name)) &&
                functions.ConstructedMethods.TryGetValue(name, out var index))
            {
                indices.Add(index.Value);
            }
        }
        indices.UnionWith(functions.DelegateInvokeHelpers.Values.Concat(functions.DelegateMulticastHelpers.Values)
            .Concat(functions.SharedVirtualDispatches.Values).Select(static index => index.Value).Concat(parts.RuntimeDispatchers)
            .Concat(parts.StartFunctions).Concat(parts.AddedTypeObjectFunctions));
        return [.. indices];
    }
}
