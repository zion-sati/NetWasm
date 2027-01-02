// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptStringRestorer(IStandaloneMethodAnalysisFactory analyses) : IKeptStringRestorer
{
    private readonly IStandaloneMethodAnalysisFactory _analyses = analyses ?? throw new ArgumentNullException(nameof(analyses));

    public EditedMethods Restore(EarlyCutoffRequest request, EditedMethods edited, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(program);
        var names = edited.Methods.Select(static method => method.Method.CanonicalName).ToHashSet(StringComparer.Ordinal);
        var kept = program.Methods.Values.Concat(program.ConstructedMethods.Values).Where(body => names.Contains(body.Method.CanonicalName))
            .DistinctBy(static body => body.Method.CanonicalName).ToDictionary(static body => body.Method.CanonicalName, Strings, StringComparer.Ordinal);
        // An edit that keeps its strings adds what it adds.
        if (edited.Methods.All(method => kept.GetValueOrDefault(method.Method.CanonicalName, []).SetEquals(method.Instructions.Strings))) return edited;
        var analysis = _analyses.Create(request.Metadata, request.Preparation);
        ImmutableArray<ReachableMethodAnalysis> restored = [.. edited.Methods.Select(Restored)];
        return edited with
        {
            Methods = restored,
            Contributions = restored.ToImmutableDictionary(static method => method.Method.CanonicalName,
                method => analysis.Contributions.Read(method, edited.Sites.DispatchCallSites.ContainsKey), StringComparer.Ordinal),
        };

        ReachableMethodAnalysis Restored(ReachableMethodAnalysis method)
        {
            var asKept = method with { Instructions = method.Instructions with { Strings = [.. kept.GetValueOrDefault(method.Method.CanonicalName, [])] } };
            return asKept with { Contribution = analysis.Fingerprints.Fingerprint(asKept) };
        }
    }

    private static HashSet<string> Strings(ManagedMethodBody body) =>
        body.Facts.Instructions.Select(static instruction => (instruction.Operand as CilOperand.UserString)?.Value).OfType<string>().ToHashSet(StringComparer.Ordinal);
}
