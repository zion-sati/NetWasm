// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The comparison of a struct's fields has no function: code that calls it has it in its place, whichever edit added the struct, and
/// so has the code that answers a virtual call with it. Both run the methods that it calls.
/// </summary>
internal sealed class AnsweringMethodFinder(IStructComparisonCallReaderFactory comparisons, IAppendableMethodClassifier appendable) : IAnsweringMethodFinder
{
    private readonly IStructComparisonCallReaderFactory _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IAppendableMethodClassifier _appendable = appendable ?? throw new ArgumentNullException(nameof(appendable));

    public CutoffFinding<IReadOnlyCollection<WrittenMethod>> Find(IEnumerable<EditedMethods> rounds, ImmutableArray<AnsweredDeclaration> answers,
        IReadOnlySet<CompiledMethodKey> written, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(rounds);
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var comparisons = _comparisons.Create(request.Metadata, metadata);
        var called = rounds.SelectMany(static round => round.Methods).SelectMany(static method => method.Instructions.CallSites)
            .Where(static site => site.ConstrainedType is { IsValueType: true })
            .SelectMany(site => comparisons.Read(new(site.ConstrainedType!, site.Target)) ?? [])
            .Concat(answers.SelectMany(static answer => answer.Targets).SelectMany(target => comparisons.Read(target) ?? [target.Method]));
        var found = new Dictionary<CompiledMethodKey, WrittenMethod>();
        foreach (var target in called.Where(method => !kept.Plans.Program.Has(method.Definition.Key, method.IsConstructed ? method : null)))
        {
            var method = new WrittenMethod(target.Definition.Key, target.IsConstructed ? target : null);
            if (written.Contains(method.Key) || !found.TryAdd(method.Key, method)) continue;
            if (!_appendable.IsAppendable(target.Definition, method.Constructed, metadata))
                return CutoffFinding<IReadOnlyCollection<WrittenMethod>>.Blocked($"{target.CanonicalName} answers a virtual call and has no function of its own");
        }

        return found.Values;
    }
}
