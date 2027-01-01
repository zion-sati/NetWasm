// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline;

internal sealed class EditedMethodAnalyzer(
    ISettledMethodAnalyzer analyzer,
    IAnalyzedSitePlanner sites,
    IMethodRepository methods,
    IMethodInstanceResolver instances) : IEditedMethodAnalyzer
{
    private readonly ISettledMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IAnalyzedSitePlanner _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances = instances ?? throw new ArgumentNullException(nameof(instances));

    public EditedMethods Analyze(IReadOnlyCollection<WrittenMethod> written, EditedProgram program)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(program);
        var settled = ImmutableArray.CreateBuilder<SettledMethod>(written.Count);
        var unanalyzed = ImmutableArray.CreateBuilder<EntityKey>();
        foreach (var method in written)
        {
            if ((method.Constructed ?? OwnInstance(method.Definition)) is { } instance) settled.Add(_analyzer.Analyze(instance, program));
            else unanalyzed.Add(method.Definition);
        }
        ImmutableArray<ReachableMethodAnalysis> analyzed = [.. settled.Select(static method => method.Analysis)];
        return new(analyzed, _sites.Plan(analyzed, program.AllocatedTypes), unanalyzed.ToImmutable())
        {
            Written = [.. settled.Select(static method => method.Written)],
            Contributions = settled.ToImmutableDictionary(static method => method.Analysis.Method.CanonicalName,
                static method => method.Contribution, StringComparer.Ordinal),
            Reduced = [.. settled.Where(static method => method.IsReduced).Select(static method => method.Analysis.Method.CanonicalName)],
            Undecided = [.. settled.Where(static method => method.IsUndecided).Select(static method => method.Analysis.Method.CanonicalName)],
        };
    }

    private MethodInstanceModel? OwnInstance(EntityKey key)
    {
        var definition = _methods.GetMethod(key);
        var instance = _instances.ResolveMethodInstance(key.Assembly, key.MetadataToken, definition.Name, 0);
        return instance.IsConstructed || instance.DeclaringType.ContainsGenericParameters || definition.GenericArity != 0 ? null : instance;
    }
}
