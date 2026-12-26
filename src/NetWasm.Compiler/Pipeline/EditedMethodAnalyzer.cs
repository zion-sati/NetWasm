// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline;

internal sealed class EditedMethodAnalyzer(
    StandaloneMethodAnalysis analysis,
    IMethodRepository methods,
    IMethodInstanceResolver instances) : IEditedMethodAnalyzer
{
    private readonly StandaloneMethodAnalysis _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances = instances ?? throw new ArgumentNullException(nameof(instances));

    public EditedMethods Analyze(IReadOnlyCollection<WrittenMethod> written, IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(written);
        var analyses = ImmutableArray.CreateBuilder<ReachableMethodAnalysis>(written.Count);
        var unanalyzed = ImmutableArray.CreateBuilder<EntityKey>();
        foreach (var method in written)
        {
            if ((method.Constructed ?? OwnInstance(method.Definition)) is { } instance)
                analyses.Add(_analysis.Analyzer.Analyze(new ReachableMethodRequest(instance)));
            else unanalyzed.Add(method.Definition);
        }
        var analyzed = analyses.ToImmutable();
        var sites = _analysis.Sites.Plan(analyzed, allocatedTypes);
        bool IsDispatchSite(string key) => sites.DispatchCallSites.ContainsKey(key);
        return new(analyzed, sites, unanalyzed.ToImmutable())
        {
            Contributions = analyzed.ToImmutableDictionary(
                static method => method.Method.CanonicalName,
                method => _analysis.Contributions.Read(method, IsDispatchSite),
                StringComparer.Ordinal),
        };
    }

    private MethodInstanceModel? OwnInstance(EntityKey key)
    {
        var definition = _methods.GetMethod(key);
        var instance = _instances.ResolveMethodInstance(key.Assembly, key.MetadataToken, definition.Name, 0);
        return instance.IsConstructed || instance.DeclaringType.ContainsGenericParameters || definition.GenericArity != 0 ? null : instance;
    }
}
