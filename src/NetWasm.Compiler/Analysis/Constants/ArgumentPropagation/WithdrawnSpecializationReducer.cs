// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Gives each method that a call the reducer did not see passes another value its own body back, the one every caller can
// call. Such a call can come late: where every caller called a copy of a method made for the lambda they pass, a later
// round that no longer knows the lambda calls the method itself, whose test for null passes a parameter's name none of the
// copies did. The method is not specialized again, so the rounds end.
internal sealed class WithdrawnSpecializationReducer(ConstantReliances reliances, IReachableMethodAnalyzer analyzer) : IReachableProgramReducer
{
    private readonly ConstantReliances _reliances = reliances ?? throw new ArgumentNullException(nameof(reliances));
    private readonly IReachableMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var broken = _reliances.Broken.Select(static one => one.Method).ToHashSet(StringComparer.Ordinal);
        if (broken.Count == 0) return ImmutableDictionary<string, CilMethodBody>.Empty;
        var changes = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Select(static body => body.Method)
            .Where(method => broken.Contains(method.CanonicalName))
            .DistinctBy(static method => method.CanonicalName)
            .ToImmutableDictionary(static method => method.CanonicalName,
                method => _analyzer.Analyze(new ReachableMethodRequest(method)).Body.Body, StringComparer.Ordinal);
        _reliances.Withdrawn.UnionWith(broken);
        foreach (var method in broken) _reliances.Relied.Remove(method);
        _reliances.Broken = [];
        return changes;
    }
}
