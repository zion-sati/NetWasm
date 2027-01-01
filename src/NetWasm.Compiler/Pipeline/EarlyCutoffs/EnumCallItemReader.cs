// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// What code asks System.Enum of an enum that it names is written in its place, from the table that an added one has
// (EnumTablePlacer). The table of one that the program had may lack the names.
internal sealed class EnumCallItemReader(IEnumAnswerReader answers, IProgramItemHasher hasher) : IHeldItemReader
{
    private readonly IEnumAnswerReader _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        if (program.AppendedTypes.IsEmpty) return [];
        var calls = analysis.Instructions.CallSites.Where(site => IsOfAdded(site.Target, site.ConstrainedType)).ToArray();
        var called = calls.Select(static site => site.Target.CanonicalName).ToHashSet(StringComparer.Ordinal);
        // The method asks about any enum where another of its calls names none.
        called.ExceptWith(analysis.Instructions.CallSites.Except(calls).Select(static site => site.Target.CanonicalName));
        return calls.Select(site => _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)))
            .Concat(analysis.Instructions.Methods.Where(method => called.Contains(method.Method.CanonicalName)).Select(method => _hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(method))));

        bool IsOfAdded(MethodInstanceModel target, CliTypeIdentity? receiver) => _answers.Read(target, metadata.Intrinsics) is not null &&
            (target.MethodArguments.IsEmpty ? receiver is not null && program.AppendedTypes.Contains(receiver) : target.MethodArguments.All(program.AppendedTypes.Contains));
    }
}
