// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class GenericCycleSession(
    INamedParameterReader parameters,
    IInstantiationGrowthDetector growth,
    IGenericRecursionBodyWriter bodies,
    int limit,
    int breadth) : IGenericCycleSession
{
    // The nearest instance of a method definition on a discovery chain: its instantiation's type arguments (the declaring
    // type's, then the method's) and how many times the definition had grown to reach it.
    private readonly record struct Occurrence(ImmutableArray<CliTypeIdentity> Arguments, int Growth);

    private readonly INamedParameterReader _parameters =
        parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly IInstantiationGrowthDetector _growth =
        growth ?? throw new ArgumentNullException(nameof(growth));
    private readonly IGenericRecursionBodyWriter _bodies =
        bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly int _limit = limit;
    private readonly int _breadth = breadth;
    private readonly Dictionary<EntityKey, ImmutableArray<bool>?> _named = [];
    // Each recorded instance's chain: the nearest occurrence of every method definition that led to it, itself
    // included. Chains share structure with their parents' chains.
    private readonly Dictionary<string, ImmutableDictionary<EntityKey, Occurrence>> _chains =
        new(StringComparer.Ordinal);
    private readonly Dictionary<EntityKey, int> _grown = [];

    public CilMethodBody? Admit(MethodInstanceModel method, IEnumerable<string> parents)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(parents);
        ImmutableArray<CliTypeIdentity> arguments = [.. method.DeclaringType.TypeArguments, .. method.MethodArguments];
        var chain = ImmutableDictionary<EntityKey, Occurrence>.Empty;
        var growth = 0;
        var chosen = false;
        // Of several routes to the method, the one along which it has grown most counts.
        foreach (var parent in parents)
        {
            if (!_chains.TryGetValue(parent, out var parentChain))
            {
                continue;
            }
            var parentGrowth = parentChain.TryGetValue(method.Definition.Key, out var previous) &&
                _growth.Detect(arguments, previous.Arguments, Named(method))
                    ? previous.Growth + 1
                    : 0;
            if (!chosen || parentGrowth > growth)
            {
                chain = parentChain;
                growth = parentGrowth;
                chosen = true;
            }
        }
        _chains[method.CanonicalName] = chain.SetItem(method.Definition.Key, new(arguments, growth));
        if (growth == 0)
        {
            return null;
        }
        var grown = _grown[method.Definition.Key] = _grown.GetValueOrDefault(method.Definition.Key) + 1;
        return growth > _limit || grown > _breadth ? _bodies.Write(method) : null;
    }

    private ImmutableArray<bool>? Named(MethodInstanceModel method)
    {
        if (!_named.TryGetValue(method.Definition.Key, out var named))
        {
            named = _parameters.Read(method);
            _named.Add(method.Definition.Key, named);
        }
        return named;
    }
}
