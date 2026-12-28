// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class NeededMethodRoundRunner(IMissingMethodFinder missing, IMissingInitializerFinder initializers) : IEditRoundRunner
{
    private readonly IMissingMethodFinder _missing = missing ?? throw new ArgumentNullException(nameof(missing));
    private readonly IMissingInitializerFinder _initializers = initializers ?? throw new ArgumentNullException(nameof(initializers));

    public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
        KeptCompilation kept, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        var found = first.Select(static method => method.Key).ToHashSet();
        var (rounds, added) = (ImmutableArray.CreateBuilder<EditedMethods>(), ImmutableArray.CreateBuilder<WrittenMethod>());
        for (var round = first; !round.IsEmpty;)
        {
            var analyzed = analysis.Methods.Analyze(round, program);
            rounds.Add(analyzed);
            round = [.. _missing.Find(analyzed, kept.Plans.Program, request.Inputs.Previous.Items, metadata)
                .Concat(_initializers.Find(analyzed, kept, request.Metadata, metadata)).Where(method => found.Add(method.Key))];
            added.AddRange(round);
        }
        return new EditRounds(rounds.ToImmutable(), added.ToImmutable());
    }
}
